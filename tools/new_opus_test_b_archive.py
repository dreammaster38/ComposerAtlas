# Copyright (c) 2026 Thomas Guenther
#
# This Source Code Form is subject to the terms of the Mozilla Public
# License, v. 2.0. If a copy of the MPL was not distributed with this
# file, You can obtain one at https://mozilla.org/MPL/2.0/.
#
# See the "License" section in README.md for details.

"""Build the phase 0 test archive using an installed Opus instrument file."""

import argparse
import gzip
import json
import re
import textwrap
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path
from xml.sax.saxutils import escape


OPUS_CLASS_ID = "ABCDEF019182FAEB2D45572D45774F70"
GZIP_MARKER = b"\x1f\x8b\x08"


def decode_state(data):
    header = data[:20]
    if data[20:23] != GZIP_MARKER:
        raise ValueError("Expected the Opus state header followed by gzip.")
    reader = zlib.decompressobj(wbits=31)
    state = json.loads(reader.decompress(data[20:]))
    if not reader.eof:
        raise ValueError("Incomplete Opus gzip stream.")
    return header, state, reader.unused_data


def synth_component(root):
    plugin = root.find('.//member[@name="Synth Slot"]/member[@name="Plugin"]')
    if plugin is None:
        raise ValueError("No instrument plug-in found.")
    uid = plugin.find('./member[@name="Plugin UID"]/string[@name="GUID"]')
    if uid is None or uid.get("value") != OPUS_CLASS_ID:
        raise ValueError("Expected the Opus VST3 instrument class.")
    component = plugin.find('./bin[@name="audioComponent"]')
    if component is None or not component.text:
        raise ValueError("Opus component state is missing.")
    return component


def build_archive(reference, instrument_file, patch_name, track_name):
    root = ET.fromstring(reference)
    tracks = root.findall('./list[@name="track"]/obj')
    if len(tracks) != 1 or tracks[0].get("class") != "MInstrumentTrackEvent":
        raise ValueError("Expected a single Cubase instrument track.")

    component = synth_component(root)
    header, performance, trailer = decode_state(bytes.fromhex(component.text))
    _, instrument, _ = decode_state(instrument_file)
    if instrument.get("class") != "Instrument" or instrument.get("name") != patch_name:
        raise ValueError(f"Expected the installed instrument {patch_name!r}.")
    if performance.get("class") != "Performance" or len(performance.get("zones", [])) != 1:
        raise ValueError("Expected an Opus performance containing a single zone.")

    performance["zones"][0]["instrument"] = instrument
    data = json.dumps(performance, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    new_component = header + gzip.compress(data, mtime=0) + trailer

    # Match the exact XML body of the Opus component. Other plug-ins can
    # have a field with the same name.
    if reference.count(component.text) != 1:
        raise ValueError("Expected exactly one matching Opus state block.")
    indent = re.search(r"\n([ \t]+)[0-9A-F]", component.text).group(1)
    suffix = component.text.rsplit("\n", 1)[1]
    rows = textwrap.wrap(new_component.hex().upper(), width=64)
    new_body = "\n" + "\n".join(indent + row for row in rows) + "\n" + suffix
    result = reference.replace(component.text, new_body, 1)

    name_pattern = r'(<obj class="MListNode" name="Node" ID="\d+">\s*<string name="Name" value=")Opus 01(")'
    escaped_name = escape(track_name, {'"': "&quot;"})
    result, count = re.subn(
        name_pattern,
        lambda match: match[1] + escaped_name + match[2],
        result,
    )
    if count != 1:
        raise ValueError("Could not identify the original track name uniquely.")

    output_component = synth_component(ET.fromstring(result))
    output_header, output_state, output_trailer = decode_state(bytes.fromhex(output_component.text))
    if (output_header, output_state, output_trailer) != (header, performance, trailer):
        raise ValueError("Generated plug-in state did not round-trip.")
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path)
    parser.add_argument("instrument", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--track-name", help="Override the generated Cubase track name.")
    options = parser.parse_args()

    raw_reference = options.reference.read_bytes()
    reference = raw_reference.decode("utf-8-sig").replace("\r\n", "\n")
    patch_name = options.instrument.stem
    track_name = options.track_name or f"Composer Atlas Test B - {patch_name.removeprefix('1st Violins ')}"
    result = build_archive(reference, options.instrument.read_bytes(), patch_name, track_name)
    with options.output.open("xb") as output:
        if raw_reference.startswith(b"\xef\xbb\xbf"):
            output.write(b"\xef\xbb\xbf")
        if b"\r\n" in raw_reference:
            result = result.replace("\n", "\r\n")
        output.write(result.encode("utf-8"))
    print(options.output.resolve())


if __name__ == "__main__":
    main()
