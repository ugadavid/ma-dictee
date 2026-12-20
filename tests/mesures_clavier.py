"""Recalcule les statistiques des séries publiées, sans lire les journaux."""
import csv
import statistics
import sys
from pathlib import Path


def timings(rows, key):
    values = [int(row[key]) for row in rows if int(row[key]) >= 0]
    return (statistics.median(values), max(values)) if values else ("", "")


def summary(name, rows):
    cases = list(dict.fromkeys(row["cas"] for row in rows))
    for case in ["tous", *cases]:
        group = [row for row in rows if case == "tous" or row["cas"] == case]
        yield [
            name, case, len(group),
            *(sum(row[key] == "True" for row in group)
              for key in ("exact", "curseur", "suivante", "presse_papiers")),
            sum(int(row["annulations"]) > 0 for row in group),
            sum(row["verdict"] == "verified" for row in group),
            *timings(group, "premiere_ms"),
            *timings(group, "stable_ms"),
            *timings(group, "verdict_ms"),
        ]


def main(folder):
    columns = ("serie,cas,n,exact,curseur,suivante,presse_papiers,retour_initial,verifie,"
               "premiere_mediane,premiere_maximum,stable_mediane,stable_maximum,"
               "verdict_mediane,verdict_maximum")
    output = csv.writer(sys.stdout, lineterminator="\n")
    output.writerow(columns.split(","))
    bad = False
    for path in sorted(folder.glob("*.csv")):
        with path.open(encoding="utf-8-sig", newline="") as stream:
            reader = csv.DictReader(stream)
            if "strategie" not in (reader.fieldnames or []):
                continue
            rows = list(reader)
        output.writerows(summary(path.stem, rows))
        for row in rows:
            if row["verdict"] == "verified" and any(
                row[key] != "True" for key in ("exact", "curseur", "voisin")
            ):
                print("Faux positif", path.name, row["cas"], row["n"], file=sys.stderr)
                bad = True
    return int(bad)


if __name__ == "__main__":
    raise SystemExit(main(Path(sys.argv[1])))
