"""Prints, per testhost process of a watchdog CSV, the number of samples and the maxima of USER objects, GDI objects and private memory.

usage: python -I Tools/test-resources/summarize-samples.py <samples.csv>
"""
import collections
import csv
import sys


def main() -> int:
    if len(sys.argv) != 2:
        print(__doc__)
        return 64
    by_pid = collections.OrderedDict()
    with open(sys.argv[1], encoding="utf-8-sig", newline="") as handle:
        for row in csv.DictReader(handle):
            by_pid.setdefault(row["pid"], []).append(row)
    for pid, rows in by_pid.items():
        users = [int(row["user"]) for row in rows]
        gdis = [int(row["gdi"]) for row in rows]
        memory = [int(row["private_mb"]) for row in rows]
        killed = any(row["action"] in ("killed", "kill-failed") for row in rows)
        print(f"pid={pid} first={rows[0]['timestamp']} samples={len(rows)} user_max={max(users)} user_last={users[-1]} "
              f"gdi_max={max(gdis)} private_mb_max={max(memory)} killed={'yes' if killed else 'no'}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
