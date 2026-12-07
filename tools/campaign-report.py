#!/usr/bin/env python3
"""Summarises the CSV files of the test campaign (docs/08-caderno-de-testes.md).

    tools/campaign-report.py out/campaign/core.csv --by difficulty,skill [--where style=Mountains] [--year 8] [--yearly]

One line per group: villages, collapse rates, population and deaths per village.
--yearly prints, per group, the mean at the start of each winter of population,
food and firewood per person, happiness, health and field fertility.
"""
import argparse
import csv
import sys
from collections import defaultdict

CAUSES = ["starved", "cold", "oldAge", "accident", "disease", "tornado"]


def read(paths):
    rows = []
    for path in paths:
        with open(path, newline="", encoding="utf-8") as handle:
            for row in csv.DictReader(handle):
                if row["final"] is None or str(row["final"]).startswith("EXCEPTION"):
                    print("EXCEPTION:", ",".join(str(v) for v in row.values() if v)[:600], file=sys.stderr)
                    continue
                rows.append(row)
    return rows


def years(row):
    return [[int(v) for v in year.split(":")] for year in row["yearly"].split("|") if year]


def pop_at(row, year):
    """Population at the start of the winter of year (1-based); 0 once the village died."""
    series = years(row)
    return series[year - 1][0] if year <= len(series) else 0


def mean(values):
    values = list(values)
    return sum(values) / len(values) if values else 0.0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("files", nargs="+")
    parser.add_argument("--by", default="difficulty,skill")
    parser.add_argument("--where", action="append", default=[])
    parser.add_argument("--yearly", action="store_true")
    args = parser.parse_args()

    rows = read(args.files)
    for condition in args.where:
        key, value = condition.split("=")
        rows = [r for r in rows if r[key] in value.split("|")]
    keys = [k for k in args.by.split(",") if k]
    order = {"easy": 0, "medium": 1, "hard": 2, "Expert": 0, "Average": 1, "mild": 0, "fair": 1, "harsh": 2}
    groups = defaultdict(list)
    for row in rows:
        groups[tuple(row[k] for k in keys)].append(row)
    ordered = sorted(groups, key=lambda g: [(order.get(v, 99), v) for v in g])

    if args.yearly:
        for group in ordered:
            members = groups[group]
            print("/".join(group), f"(n={len(members)})")
            length = max(len(years(r)) for r in members)
            for y in range(length):
                data = [years(r)[y] for r in members if y < len(years(r)) and years(r)[y][0] > 0]
                if not data:
                    break
                print(f"  y{y + 1:>2}: alive {len(data):3}  pop {mean(d[0] for d in data):6.1f}  food/p {mean(d[1] for d in data):6.1f}  "
                      f"wood/p {mean(d[2] for d in data):5.1f}  happy {mean(d[3] for d in data):4.0f}  health {mean(d[4] for d in data):4.0f}"
                      + (f"  soil {mean(d[5] for d in data):4.0f}" if len(data[0]) > 5 else "")
                      + (f"  tools {mean(d[6] for d in data):5.1f}" if len(data[0]) > 6 else ""))
        return

    span = max(int(r["years"]) for r in rows)
    marks = [y for y in (5, 8, 10, 12, 20, 30) if y <= span]
    header = ["group", "n", "coll_end%", "ever%", "med_coll_y"] + [f"pop_y{y}" for y in marks] + [f"half_y{y}%" for y in marks]
    header += ["peak", "meanPop"] + CAUSES + ["extinct%", "clean_w"]
    print("\t".join(header))
    for group in ordered:
        members = groups[group]
        n = len(members)
        collapse_months = sorted(int(r["collapseMonth"]) for r in members if int(r["collapseMonth"]) >= 0)
        line = ["/".join(group), str(n),
                f"{100 * mean(int(r['collapsed']) for r in members):.0f}",
                f"{100 * len(collapse_months) / n:.0f}",
                f"{collapse_months[len(collapse_months) // 2] / 12:.1f}" if collapse_months else "-"]
        line += [f"{mean(pop_at(r, y) for r in members):.0f}" for y in marks]
        line += [f"{100 * mean(1 if 0 <= int(r['collapseMonth']) < y * 12 else 0 for r in members):.0f}" for y in marks]
        line += [f"{mean(int(r['peak']) for r in members):.0f}", f"{mean(float(r['meanPop']) for r in members):.0f}"]
        line += [f"{mean(int(r[c]) for r in members):.1f}" for c in CAUSES]
        line += [f"{100 * mean(1 if int(r['final']) == 0 else 0 for r in members):.0f}",
                 f"{mean(int(r['firstCleanWinter']) for r in members if int(r['firstCleanWinter']) >= 0):.1f}"]
        print("\t".join(line))


if __name__ == "__main__":
    main()
