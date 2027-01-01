"""Read a published u8Edit listing into a new local snapshot. No submission methods."""
import argparse
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import sys
import urllib.error
import urllib.request

BASE = Path(__file__).resolve().parent
SNAPSHOTS = BASE.parent / "bin/Publication/snapshots"
STORE_ID = "9NLVNH1NRFT0"
STORE_URL = "https://manage.devcenter.microsoft.com/v1.0/my/applications/" + STORE_ID
REPOSITORY = "https://github.com/powro79/u8Edit"
GITHUB_URL = "https://api.github.com/repos/powro79/u8Edit/releases/tags/"


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def get_json(url, token=None):
    headers = {"User-Agent": "u8Edit-listing-review", "Accept": "application/json"}
    if token:
        if not url.startswith(STORE_URL) or not re.fullmatch(r"[a-zA-Z0-9._~+/-]+=*", token):
            raise ValueError("Invalid Store authorization")
        headers["Authorization"] = "Bearer " + token
    request = urllib.request.Request(url, headers=headers, method="GET")
    with urllib.request.build_opener(NoRedirect()).open(request, timeout=30) as response:
        return json.load(response)


def github_release(data, tag):
    """Support the GitHub REST response and the equivalent gh release view JSON."""
    if (data.get("tag_name", data.get("tagName")) != tag
            or data.get("draft", data.get("isDraft")) is not False
            or data.get("html_url", data.get("url")) != REPOSITORY + "/releases/tag/" + tag
            or not isinstance(data.get("body"), str)):
        raise ValueError("Expected the published u8Edit release for " + tag)
    return dict(tag_name=tag, draft=False, html_url=REPOSITORY + "/releases/tag/" + tag, body=data["body"])


def store_fields(base):
    fields = {k[0].upper() + k[1:]: base[k] for k in ("description", "title", "releaseNotes", "shortDescription")
              if k in base}
    for key, prefix in [("features", "Feature"), ("keywords", "SearchTerm")]:
        if key in base:
            if not isinstance(base[key], list):
                raise ValueError("Invalid listing array")
            for i, value in enumerate(base[key], 1):
                fields[prefix + str(i)] = value
    # Retain captions, never the download URLs, filenames or package information.
    shots = [img for img in base.get("images", []) if img["imageType"] == "Screenshot"]
    for i, shot in enumerate(shots, 1):
        if "description" in shot:
            fields["DesktopScreenshotCaption" + str(i)] = shot["description"]
    if any(v is not None and not isinstance(v, str) for v in fields.values()):
        raise ValueError("Unexpected Store text type")
    return {k: v or "" for k, v in fields.items()}


def published_store(token):
    if not token:
        raise ValueError("Set U8EDIT_STORE_TOKEN in this process for an authorized read")
    app = get_json(STORE_URL, token)
    published = app.get("lastPublishedApplicationSubmission") or {}
    identifier = published.get("id")
    if app["id"] != STORE_ID or not isinstance(identifier, str) or not re.fullmatch("[0-9]+", identifier):
        raise ValueError("No matching last published submission")
    submission = get_json(STORE_URL + "/submissions/" + identifier, token)
    if submission["id"] != identifier or not submission["listings"]:
        raise ValueError("Missing or unexpected published submission")
    fields, overrides = {}, []
    for code, listing in submission["listings"].items():
        fields[code] = store_fields(listing["baseListing"])
        if listing.get("platformOverrides"):
            overrides.append(code)
    return dict(product=STORE_ID, submission=identifier, listings=fields, overrides=overrides)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("platform", choices=["github", "store"])
    parser.add_argument("--version", help="archived GitHub version, defaults to latestPublished")
    args = parser.parse_args()
    product = json.loads((BASE / "product.json").read_text(encoding="utf-8-sig"))
    if product["store"]["id"] != STORE_ID or product["repository"] != REPOSITORY:
        parser.error("Product identity mismatch")
    if args.platform == "store":
        if args.version:
            parser.error("Store reads the last published submission only")
        data = published_store(os.environ.get("U8EDIT_STORE_TOKEN"))
        label = "store-" + data["submission"]
    else:
        tag = "v" + (args.version or product["latestPublished"])
        if not re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+", tag) or not (BASE / "history/github" / (tag + ".md")).is_file():
            parser.error("Unknown release")
        data = github_release(get_json(GITHUB_URL + tag), tag)
        label = "github-" + tag
    now = datetime.now(timezone.utc)
    data["retrieved"] = now.isoformat(timespec="seconds")
    SNAPSHOTS.mkdir(parents=True, exist_ok=True)
    path = SNAPSHOTS / f"{label}-{now:%Y%m%dT%H%M%SZ}.json"
    with path.open("x", encoding="utf-8") as file:
        json.dump(data, file, ensure_ascii=False, indent=2)
    print(path)


if __name__ == "__main__":
    try:
        main()
    except urllib.error.HTTPError as error:
        sys.exit(f"Read failed (HTTP {error.code}). Check access and product availability.")
    except (OSError, ValueError, KeyError, TypeError, AttributeError) as error:
        # Never echo HTTP bodies, tokens or headers.
        sys.exit("Read failed. Check connectivity, response format and access. "
                 "The Store requires U8EDIT_STORE_TOKEN. " + type(error).__name__)
