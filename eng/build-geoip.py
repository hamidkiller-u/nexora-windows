"""Pack DB-IP country CSV into deterministic, non-overlapping IPv4 ranges.

Usage: python eng/build-geoip.py INPUT.csv nexora/Nexora.App.GeoIp.ipv4-country.bin.gz
Source and redistribution attribution: licenses/geoip/NOTICE.md
"""
import csv
import gzip
import hashlib
import ipaddress
from pathlib import Path
import struct
import sys

source, target = map(Path, sys.argv[1:])
records = []
for start, end, country in csv.reader(source.read_text(encoding="utf-8").splitlines()):
    first, last = int(ipaddress.IPv4Address(start)), int(ipaddress.IPv4Address(end))
    assert first <= last and len(country) == 2 and country.isascii() and country.isalpha()
    if records:
        assert records[-1][1] < first, "Input ranges overlap or are unsorted"
        if records[-1][1] + 1 == first and records[-1][2] == country:
            records[-1] = records[-1][0], last, country
            continue
    records.append((first, last, country))
data = b"NXG2" + struct.pack(">I", len(records))
data += b"".join(struct.pack(">II2s", a, b, c.encode("ascii")) for a, b, c in records)
target.write_bytes(gzip.compress(data, mtime=0))
print(f"{len(records)} ranges; {target.stat().st_size} compressed bytes")
print(f"CSV SHA-256: {hashlib.sha256(source.read_bytes()).hexdigest()}")
