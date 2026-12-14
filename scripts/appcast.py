#!/usr/bin/env python3
"""Adds a release to site/appcast.xml, the Sparkle update feed (docs/RELEASE_PLAN.md, section 3).

    scripts/appcast.py --version 1.0.1 --build 42 --url https://.../SkyDrift-1.0.1.dmg \
        --sparkle 'sparkle:edSignature="..." length="123"' [--notes Packaging/WhatsNew.json] [--feed site/appcast.xml]

--sparkle is the line Sparkle's sign_update prints. The newest release goes first; an older entry with
the same build number is replaced. Release notes come from WhatsNew.json's entry for the version.
"""
import argparse
import email.utils
import html
import json
import re
import sys
from pathlib import Path

EMPTY = """<?xml version="1.0" encoding="utf-8"?>
<rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle" xmlns:dc="http://purl.org/dc/elements/1.1/">
  <channel>
    <title>SkyDrift</title>
    <link>https://skydriftmac.app/appcast.xml</link>
    <description>Updates to SkyDrift.</description>
    <language>en</language>
  </channel>
</rss>
"""


def notes_html(path, version):
    try:
        entries = json.loads(Path(path).read_text())
    except (OSError, ValueError):
        return f"<p>SkyDrift {html.escape(version)}.</p>"
    for entry in entries:
        if entry.get("version") == version:
            items = "".join(f"<li>{html.escape(item)}</li>" for item in entry.get("items", []))
            title = html.escape(entry.get("title", f"What's new in {version}"))
            return f"<h2>{title}</h2><ul>{items}</ul>"
    return f"<p>SkyDrift {html.escape(version)}.</p>"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--build", required=True)
    parser.add_argument("--url", required=True)
    parser.add_argument("--sparkle", required=True, help="sign_update's output")
    parser.add_argument("--notes", default="Packaging/WhatsNew.json")
    parser.add_argument("--feed", default="site/appcast.xml")
    parser.add_argument("--minimum-system", default="14.0")
    args = parser.parse_args()

    signature = re.search(r'sparkle:edSignature="([^"]+)"', args.sparkle)
    length = re.search(r'length="(\d+)"', args.sparkle)
    if not signature or not length:
        sys.exit(f"Could not read sign_update's output: {args.sparkle!r}")

    feed = Path(args.feed)
    text = feed.read_text() if feed.exists() else EMPTY
    # Drop an earlier entry for the same build (a re-run).
    text = re.sub(r"\n\s*<item>(?:(?!</item>).)*?<sparkle:version>" + re.escape(args.build)
                  + r"</sparkle:version>.*?</item>", "", text, flags=re.S)
    item = f"""
    <item>
      <title>Version {html.escape(args.version)}</title>
      <pubDate>{email.utils.formatdate(usegmt=True)}</pubDate>
      <sparkle:version>{html.escape(args.build)}</sparkle:version>
      <sparkle:shortVersionString>{html.escape(args.version)}</sparkle:shortVersionString>
      <sparkle:minimumSystemVersion>{html.escape(args.minimum_system)}</sparkle:minimumSystemVersion>
      <description><![CDATA[{notes_html(args.notes, args.version)}]]></description>
      <enclosure url="{html.escape(args.url, quote=True)}" length="{length.group(1)}" type="application/octet-stream" sparkle:edSignature="{signature.group(1)}"/>
    </item>"""
    marker = "<language>en</language>"
    if marker not in text:
        sys.exit(f"{feed} has no {marker} line to add the release after")
    text = text.replace(marker, marker + item, 1)
    feed.write_text(text)
    print(f"Added {args.version} ({args.build}) to {feed}")


if __name__ == "__main__":
    main()
