"""Render the standalone u8Edit privacy notice from this checkout, without network access."""
from datetime import date
from html import escape as h
from string import Template
import xml.etree.ElementTree as ET

import build


def render():
    product = build.product
    effective = date.fromisoformat(product["privacyEffective"]).isoformat()
    tags = [build.reference, *(t for t in build.locales if t != build.reference)]
    links, articles = [], []
    for tag in tags:
        locale = build.locales[tag]
        name = h(locale["name"])
        web = build.load("locales/" + tag)["web"]
        strings = build.ROOT / "localization/strings" / (tag + ".resx")
        ui = {item.attrib["name"]: item.findtext("value") for item in ET.parse(strings).findall("data")}
        language = h(ui["Language.Menu"], quote=True)
        text = build.privacy(tag, build.ui_labels(ui, tag))
        # Keep the original Store and directory fragments, including #en for en-US.
        text += "<p>" + h(build.load("policy-text")[tag]["hosting"]) + "</p>"
        alias = ' id="en"' if tag == build.reference else ""
        links.append(f'<a href="#{tag}" lang="{tag}" dir="auto">{name}</a>')
        articles.append(f"""<article id="{tag}" lang="{tag}" dir="{locale.get('dir', 'ltr')}" data-language="{language}">
<h2{alias}>{h(web['privacy'])} <span>· <bdi>{name}</bdi></span></h2>
<p class="date">{h(web['effectiveDate'])} · <time datetime="{effective}" dir="ltr">{effective}</time></p>
{text}
</article>""")
    return Template(build.read(build.BASE / "policy.html")).substitute(
        reference=build.reference, publisher=h(product["publisher"]), store=product["store"]["id"],
        version=h(product["latestPublished"]), links="\n".join(links), articles="\n".join(articles))


if __name__ == "__main__":
    directory = build.OUTPUT / "policy"
    directory.mkdir(parents=True, exist_ok=True)
    (directory / "index.html").write_bytes(render().encode("utf-8"))
    (directory / "icon.png").write_bytes((build.MEDIA / "icon.png").read_bytes())
    print(f"{len(build.locales)} policies in {directory}")
