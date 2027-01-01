"""Self-contained local review, with no external assets or submission controls."""
from html import escape as h
import json
from string import Template

import build

NAMES = {"store": "Microsoft Store", "github": "GitHub Releases", "site": "Site"}


def text(value):
    return f'<div class="text" dir="auto">{h(value)}</div>'


def comparisons(reports):
    parts = []
    for platform, report in reports.items():
        name = NAMES[platform]
        if report is None:
            parts.append(f'<p class="muted">{name} · Aucune référence fournie</p>')
            continue
        changes = report["differences"]
        parts.append(f'<details><summary>{h(report["source"])} · Concordances ({report["matched"]}) · '
                     f'Écarts ({len(changes)}) · À vérifier ({len(report["unverified"])})</summary>')
        if "retrieved" in report:
            parts.append(f'<p>Lecture du {h(str(report["retrieved"]))}</p>')
        if report.get("partial"):
            parts.append('<p class="notice">Comparaison limitée aux champs visibles des fiches publiques. '
                         'Une langue sans référence distincte reste à vérifier dans Partner Center.</p>')
        if platform == "github":
            parts.append("<p>Texte publié comparé à l’archive Git. Les résumés sélectionnés figurent séparément.</p>")
            if not changes:
                parts.append('<div class="block">' + text(report["original"]) + '</div>')
        for change in changes:
            old = text(change["before"]) if change["before"] is not None else "<em>Absent de la référence</em>"
            parts.append(f'<h3>{h(change["key"])}</h3><div class="grid">'
                         f'<div class="block"><strong>Référence</strong>{old}</div>'
                         f'<div class="block"><strong>Local</strong>{text(change["after"])}</div></div>')
        for key, label in [("unverified", "Non vérifiés"), ("preserved", "Hors sélection ou hors périmètre")]:
            if report[key]:
                parts.append(f'<details><summary>{label} ({len(report[key])})</summary>'
                             f'<p class="muted">{h(", ".join(report[key]))}</p></details>')
        parts.append("</details>")
    return "".join(parts)


def listing(tag, fields, files):
    if "Description" not in fields:
        return ""
    # Use precisely the paths from the manual review, even when the CSV omits this locale.
    images = json.loads(files[f"review/{tag}.json"])["fields"]
    features = "".join(f'<li>{h(fields["Feature" + str(i)])}</li>' for i in range(1, 7))
    terms = " · ".join(h(fields["SearchTerm" + str(i)]) for i in range(1, 8))
    gallery = []
    for i in range(1, len(build.gallery) + 1):
        src = images[f"DesktopScreenshot{i}"].removeprefix("../")
        caption = h(fields[f"DesktopScreenshotCaption{i}"])
        gallery.append(f'<figure><a href="{src}"><img src="{src}" alt="{caption}" loading="lazy"></a>'
                       f'<figcaption>{caption}</figcaption></figure>')
    icon = images["StoreLogo300x300"].removeprefix("../")
    return f"""<h3>Microsoft Store · <a href="{icon}">{h(fields["Title"])}</a></h3>
<div lang="{tag}" dir="{build.locales[tag].get('dir', 'ltr')}">
<strong>{h(fields['ShortDescription'])}</strong><div class="block">{text(fields['Description'])}</div>
<ol>{features}</ol><p class="muted">{terms}</p><div class="grid">{''.join(gallery)}</div></div>"""


def render(version, records, files, reports):
    draft = build.is_preview(version)
    title = "Prochaine version · Brouillon" if draft else f"v{version} · Notes de version"
    if build.is_current(version):
        title = f"u8Edit {version} · Version publiée"
    if version == build.candidate:
        title = f"u8Edit {version} · Version candidate"
    scope = f'Sélection de {len(records)} sur {len(build.locales)} localisations validées'
    links, cards, options = [], [], []
    if "store" in reports:
        count = sum(bool(r["store"]) for r in records.values())
        scope += f" · Colonnes Store ({count}) · Fiches hors CSV ({len(records) - count})"
        if count:
            links.append(f'<a href="{build.FOLDER.name}/listings.csv">CSV Store à vérifier</a>')
    if "github" in reports:
        label = "Proposition GitHub" if draft else "Résumés GitHub"
        links.append(f'<a href="github/{version}/release.md">{label}</a>')
        if not draft:
            links.append(f'<a href="github/{version}/original.md">Archive originale</a>')
    if any(reports.values()):
        links.append('<a href="comparison.json">Écarts JSON</a>')
    for tag, record in records.items():
        locale = build.locales[tag]
        name = h(locale["name"])
        options.append(f'<option value="{tag}" dir="auto">{name} · {tag}</option>')
        card = [f'<article id="{tag}"><h2><bdi lang="{tag}">{name}</bdi> · {tag}</h2>']
        nav = []
        if "site" in reports:
            nav.append(f'<a href="site/{build.page(tag)}">Page locale</a>')
        if "github" in reports:
            nav.append(f'<a href="github/{version}/{tag}.md">Résumé Markdown</a>')
        if "store" in reports:
            nav.append(f'<a href="review/{tag}.json">Fiche JSON</a>')
            if record["store"]:
                nav.append(f'<mark>Store · {h(record["store"])}</mark>')
            else:
                code = locale.get("candidate")
                reason = "Code à confirmer · " + h(code) if code else "Aucun code confirmé"
                card.append(f'<p class="notice">{reason}. Fiche exclue du CSV Store.</p>')
        heading = "Notes proposées" if draft else "Notes de version"
        card.append(f'<nav>{"".join(nav)}</nav><h3>{heading}</h3>')
        card.append(f'<div class="block" lang="{tag}">{text(record["note"])}</div>')
        if draft:
            previous = build.load("releases/" + tag)[build.latest]
            card.append(f'<details><summary>Résumé local de la v{build.latest}</summary>'
                        f'<div class="block" lang="{tag}">{text(previous)}</div></details>')
        card.extend([listing(tag, record["fields"], files), "</article>"])
        cards.extend(card)
    return Template(build.read(build.BASE / "preview.html")).substitute(
        version=version, heading=title, scope=scope, links="".join(links),
        comparisons=comparisons(reports), options="".join(options), articles="".join(cards)).encode()
