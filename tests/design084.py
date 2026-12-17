"""Verify actual handoff documents and prototype inventory without rendering the app."""
import csv
from pathlib import Path
import re
import sys
import unicodedata
import xml.etree.ElementTree as ET
import zipfile
import pymupdf
from PIL import Image


def norm(text):
    return re.sub(r"\s+", "", unicodedata.normalize("NFKC", text))


def rows(file):
    with file.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


root = Path(sys.argv[1])
d = root / "设计资料"
cards = rows(d / "需求追踪表.csv")
tests = {x["需求"]: x["动作与预期"] for x in rows(d / "验收矩阵.csv")}
with zipfile.ZipFile(next(d.glob("*.docx"))) as z:
    word = ET.fromstring(z.read("word/document.xml"))
with pymupdf.open(next(d.glob("*.pdf"))) as pdf:
    sources = dict(pdf="".join(page.get_text() for page in pdf),
                   docx="".join(e.text or "" for e in word.iter() if e.tag.endswith("}t")),
                   md=next(d.glob("*任务书.md")).read_text("utf-8-sig"))
modules = {p.name.split("-")[0]: norm(p.read_text("utf-8-sig")) for p in (d / "模块任务").glob("*.md")}
errors = []
sources = {fmt: norm(text) for fmt, text in sources.items()}
for r in cards:
    key, stage = r["编号"], r["阶段"]
    heading = key + stage + "·界面" + r["页面"] + "·选项" + r["选项"]
    body = r["确认范围"] + "实施" + r["工作项"] + "。" + r["用例"] + tests[key] + "。"
    for fmt, text in sources.items():
        if text.count(norm(heading + body)) != 1:
            errors.append((fmt, key))
    if modules[stage].count("##" + key + "·") != 1 or norm(r["用例"] + tests[key]) not in modules[stage]:
        errors.append(("module", key))
if len(cards) != 70 or len(tests) != 70 or len(modules) != 10 or errors:
    raise ValueError(errors)
print("PASS R62 70 full cards in Word, PDF, Markdown and test IDs across 10 modules")
views = rows(next(root.glob("40a-*.csv")))
if {(int(r["页码"]), int(r["主题序号"])) for r in views} != {(p,t) for p in range(1,23) for t in range(1,5)} or len(views)!=88:
    raise ValueError("prototype grid")
for r in views:
    if r["标题匹配"] != "一致" or int(r["画布横溢出"]) or int(r["画布纵溢出"]):
        raise ValueError(r)
    if r["主题序号"] == "1":
        path = d / "界面" / (r["页码"] + "-" + r["页面"] + ".png")
        with Image.open(path) as pic:
            if pic.size != (int(r["页面宽"]), int(r["页面高"])):
                raise ValueError(path.name)
            pic.verify()
print("PASS R65 22 PNG sizes and integrity vs 88 existing prototype records, not a production screenshot match")
