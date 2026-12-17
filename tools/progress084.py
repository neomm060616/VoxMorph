"""Validate the canonical 70 rows. Mirror only explicit review decisions into handoff tables."""
import argparse
from collections import Counter
import csv
import io
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
STATES = ("已设计", "开发中", "已实现", "部分验收", "完整验收")


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))


def sync(root, write=False):
    records = read(ROOT / "docs/进度084.csv")
    decisions = {r["编号"]: r for r in records}
    expected = {"R%02d" % n for n in range(1, 71)}
    if len(records) != 70 or set(decisions) != expected:
        raise ValueError("duplicate or missing R01–R70")
    for rid, r in decisions.items():
        if r["统一进度"] not in STATES or not r["证据索引"].strip():
            raise ValueError(rid + " missing decision or evidence")
        if r["统一进度"] != "完整验收" and not r["待完成"].strip():
            raise ValueError(rid + " missing gap")
    pending = read(ROOT / "docs/A1待验084.csv")
    covered = {rid for row in pending for rid in row["关联需求"].split()}
    if covered != {k for k,v in decisions.items() if v["阶段"] == "A1"}:
        raise ValueError("A1 follow-up mapping")
    if len({row["事项"] for row in pending}) != len(pending) or any(not all(r.values()) for r in pending):
        raise ValueError("missing condition or duplicate A1 item")
    design = root / "设计资料"
    files = [next(root.glob("02-*.csv")), design / "需求追踪表.csv",
             design / "验收矩阵.csv", next(root.glob("42a-*.csv"))]
    changes = {}
    for i, path in enumerate(files):
        rows = read(path)
        required = expected if i != 3 else {k for k, v in decisions.items() if v["阶段"] == "A1"}
        seen = set()
        for row in rows:
            rid = "R%02d" % int(row["编号"]) if i == 0 else row["编号" if i == 1 else "需求"]
            if rid not in required or rid in seen:
                raise ValueError(f"{path.name}: {rid}")
            seen.add(rid)
            item = decisions[rid]
            if i in (1, 2) and row["阶段"] != item["阶段"]:
                raise ValueError(rid + " stage drift")
            if i < 2 and row["已确认范围" if not i else "确认范围"] != item["确认范围"]:
                raise ValueError(rid + " scope drift")
            if i and row["用例"] != "T" + rid[1:]:
                raise ValueError(rid + " test mismatch")
            state = item["统一进度"]
            fields = {"统一进度": state, "统一证据": item["证据索引"], "统一待办": item["待完成"]}
            if i in (1, 2):
                field = "研发状态" if i == 1 else "结果"
                fields["历史" + field] = row.get("历史" + field, row[field])
                fields[field] = state
            if not write and any(row.get(key) != value for key, value in fields.items()):
                raise ValueError(rid + " stale mirror in " + path.name)
            row.update(fields)
        if seen != required:
            raise ValueError(path.name + " missing IDs")
        out = io.StringIO(newline="")
        writer = csv.DictWriter(out, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)
        changes[path] = out.getvalue().encode("utf-8-sig")
    if write:
        for path, data in changes.items():
            tmp = path.with_suffix(".progress.tmp")
            tmp.write_bytes(data)
            tmp.replace(path)
        return sync(root)
    counts = Counter(r["统一进度"] for r in records)
    print("PASS 70 IDs, scope, stage and test mapping, 4 ledgers", {k: counts[k] for k in STATES})


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("root", type=Path)
    parser.add_argument("--sync", action="store_true")
    args = parser.parse_args()
    sync(args.root, args.sync)
