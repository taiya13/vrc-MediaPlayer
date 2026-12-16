"""書き出したカタログ一式が Unity 側のクラスと噛み合っているかを確かめる。

Unity 本体はここでは動かせないので、確かめられるのは次の範囲だけ:
  - .asset が YAML として読め、文字列が崩れずに戻る
  - .asset のフィールド名が MediaCatalogAsset.Entry の C# と一致する
  - スクリプトの guid がリポジトリの MediaCatalogAsset.cs.meta と一致する
  - .builder.json のキーが CatalogItemMeta / CatalogSidecar の C# と一致する
  - zip が壊れておらず、中身が同じ
"""

import base64
import io
import json
import pathlib
import re
import subprocess
import sys
import zipfile

import yaml

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent.parent
CATALOG = REPO / "Assets/SmartMediaPlatform/Catalog/Assets/MediaCatalogAsset.cs"
SIDECAR = REPO / "Assets/SmartMediaPlatform/CatalogBuilder/Runtime/CatalogSidecar.cs"

failures = []


def check(condition, message):
    if not condition:
        failures.append(message)


class UnityLoader(yaml.SafeLoader):
    pass


UnityLoader.add_multi_constructor("tag:unity3d.com,2011:", lambda loader, suffix, node: loader.construct_mapping(node, deep=True))


def public_fields(source, class_name):
    body = re.search(r"class " + class_name + r"\b.*?\{(.*?)\n        \}", source, re.S).group(1)
    return set(re.findall(r"public [\w\[\]]+ (\w+)\s*(?:=|;)", body))


def serialized_fields(source):
    return set(re.findall(r"\[SerializeField\] private [\w\[\]]+ (\w+)", source))


dump = json.loads(subprocess.run(["node", str(HERE / "dump_files.mjs")], check=True, capture_output=True, text=True).stdout)
files = {f["path"].split("/")[-1]: f["content"] for f in dump["files"]}
items = dump["items"]

# ── .asset
asset = yaml.load(files["お気に入り.asset"], Loader=UnityLoader)["MonoBehaviour"]
catalog_source = CATALOG.read_text(encoding="utf-8")

script_guid = re.search(r"^guid: (\w+)", (CATALOG.parent / "MediaCatalogAsset.cs.meta").read_text(), re.M).group(1)
check(asset["m_Script"]["guid"] == script_guid, "m_Script の guid がスクリプトの .meta と違う")
check(asset["m_Name"] == "お気に入り", "m_Name がファイル名と違う")

expected_object_fields = serialized_fields(catalog_source)
actual_object_fields = {k for k in asset if not k.startswith("m_")}
check(actual_object_fields == expected_object_fields, f"アセットのフィールドが違う: {actual_object_fields} != {expected_object_fields}")

entry_fields = public_fields(catalog_source, "Entry")
expected_entries = dump["entries"]
check(len(asset["_entries"]) == len(expected_entries), "曲の数が違う")
for entry, expected in zip(asset["_entries"], expected_entries):
    check(set(entry) == entry_fields, f"Entry のフィールドが違う: {set(entry)} != {entry_fields}")
    # 別の YAML パーサー(PyYAML)で読んでも、拡張機能が書いたつもりの値がそのまま戻るか。
    check(entry == expected, f"書いた値と読めた値が違う: {entry!r} != {expected!r}")

check(expected_entries[0]["Url"] == "https://www.youtube.com/watch?v=dQw4w9WgXcQ", "YouTube の URL が違う")
check(expected_entries[2]["Title"] == "abcdefghijk", "曲名が空なら ID で代用")
check(expected_entries[3]["Id"] == "0012" and expected_entries[3]["Type"] == 1, "読み込んだ曲の ID・種別が変わった")
check(expected_entries[3]["Url"] == "https://example.com/stream.m3u8", "YouTube 以外の URL が変わった")
check(expected_entries[3]["Tags"] == ["tag: a", "- b", ""], "タグが変わった")

# ── .asset.meta
meta = yaml.safe_load(files["お気に入り.asset.meta"])
check(meta["guid"] == "0123456789abcdef0123456789abcdef", "meta の guid が違う")
check(meta["NativeFormatImporter"]["mainObjectFileID"] == 11400000, "mainObjectFileID が違う")

# ── .builder.json
sidecar_source = SIDECAR.read_text(encoding="utf-8")
sidecar = json.loads(files["お気に入り.builder.json"])
check(set(sidecar) == public_fields(sidecar_source, "CatalogSidecar"), f"CatalogSidecar のキーが違う: {set(sidecar)}")
meta_fields = public_fields(sidecar_source, "CatalogItemMeta")
for item in sidecar["Items"]:
    check(set(item) == meta_fields, f"CatalogItemMeta のキーが違う: {set(item)} != {meta_fields}")

# ── .browser.json
backup = json.loads(files["お気に入り.browser.json"])
check(backup["items"] == items, "予備の中身が違う")
check(backup["items"][0]["songEndSeconds"] == 190.2, "曲の終わりが予備に残っていない")

# ── zip
archive = zipfile.ZipFile(io.BytesIO(base64.b64decode(dump["zip"])))
check(archive.testzip() is None, "zip の CRC が合わない")
for info in archive.infolist():
    original = next(f["content"] for f in dump["files"] if f["path"] == info.filename)
    check(archive.read(info).decode("utf-8") == original, f"zip の中身が違う: {info.filename}")
check(len(archive.infolist()) == len(dump["files"]), "zip のファイル数が違う")

if failures:
    print("\n".join("NG: " + f for f in failures))
    sys.exit(1)
print(f"OK: アセット {len(items)} 曲・meta・覚え書き・予備・zip を確認しました")
