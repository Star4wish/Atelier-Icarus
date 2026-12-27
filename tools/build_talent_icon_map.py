"""Parse the v0.4 6.3-6.5 talent tables and assign every one of 219 talent nodes to the 41-icon tech art library.

Outputs assets/talent-icon-assignment.json and src/Atelier-Icarus/TalentArtBindings.Generated.cs.
Node ids match the existing core: CK-fire-5-0 for key nodes, combat.fire.r06.c0 for allocated numeric nodes,
combat.fire.r01.common for common numeric nodes. This is art binding data; it does not claim the talent UI is wired.
"""
from pathlib import Path
import json
import re

ROOT = Path(__file__).resolve().parent.parent
DOC = ROOT.parent / "开发文档" / "伊卡洛斯装备与天赋树-开发方案与难度评估-v0.4.md"
TECH_MANIFEST = ROOT / "assets" / "seedream-tech-manifest.json"
OUT_JSON = ROOT / "assets" / "talent-icon-assignment.json"
OUT_CS = ROOT / "src" / "Atelier-Icarus" / "TalentArtBindings.Generated.cs"

text = DOC.read_text(encoding="utf-8")
manifest = json.loads(TECH_MANIFEST.read_text(encoding="utf-8"))
valid_icons = {i["key"] for i in manifest["items"]}

TREES = [
    ("fire", "firepower", "火力", "6.3 火力系", "光矛", "弹幕", "蜂群", ["lance", "barrage", "swarm"], ["crest_firepower"]),
    ("survival", "survival", "生存", "6.4 生存系", "壁垒", "铁壁", "工蜂", ["bulwark", "ironwall", "drone_worker"], ["crest_survival"]),
    ("mobility", "mobility", "机动", "6.5 机动系", "疾行", "星跃", "反应堆", ["sprint", "warp", "reactor"], ["crest_mobility"]),
]


def cell_name(cell: str) -> str:
    m = re.search(r"\*\*(.+?)\*\*", cell)
    if m:
        return m.group(1).strip()
    m = re.match(r"\s*([^（(]+?)\s*[（(]3[)）]", cell)
    if not m:
        raise ValueError("Cannot parse name from cell: " + cell)
    return m.group(1).strip()


def fire_stat(name: str, eff: str, col: int, row: int) -> str:
    if col == 2:
        return "tech_stat_drone"
    s = name + " " + eff
    if col == 1:
        if any(k in s for k in ["穿甲", "穿甲弹芯", "穿透", "无视护甲"]):
            return "tech_stat_armor_pen"
        if any(k in s for k in ["射速", "供弹", "弹链", "齐射", "密度", "饱和打击", "火控超载", "散布"]):
            return "tech_stat_fire_rate"
        if any(k in s for k in ["射程", "范围"]):
            return "tech_stat_range"
        if any(k in s for k in ["能耗", "弹药"]):
            return "tech_stat_energy"
        if "暴击" in s:
            return "tech_stat_crit"
        return "tech_stat_damage"
    # Main cannon / photon-lance branch.
    if "暴击" in s:
        return "tech_stat_crit"
    if any(k in s for k in ["对护盾", "穿甲", "穿透"]):
        return "tech_stat_armor_pen"
    if any(k in s for k in ["射程", "弹道", "散布"]):
        return "tech_stat_range"
    if any(k in s for k in ["间隔", "射速"]):
        return "tech_stat_fire_rate"
    if any(k in s for k in ["能量容量", "能耗"]):
        return "tech_stat_energy"
    return "tech_stat_damage"


def survival_stat(name: str, eff: str, col: int, row: int) -> str:
    s = name + " " + eff
    if col == 0:
        if any(k in s for k in ["充能", "回响", "过载", "永恒护盾"]):
            return "tech_stat_shield_recharge"
        return "tech_stat_shield_capacity"
    if col == 1:
        if any(k in s for k in ["反伤", "减伤", "抗性", "涂层", "韧性", "复合装甲"]):
            return "tech_stat_resist"
        if any(k in s for k in ["HP", "生命", "回复", "再生", "装甲板", "结构强化", "不屈", "致死", "低血", "自修复"]):
            return "tech_stat_armor_hp"
        return "tech_stat_resist"
    if any(k in s for k in ["拾取", "物流"]):
        return "tech_stat_pickup"
    return "tech_stat_drone"


def mobility_stat(name: str, eff: str, col: int, row: int) -> str:
    if col == 0:
        return "tech_stat_speed"
    if col == 1:
        return "tech_stat_warp"
    return "tech_stat_energy"


COMMON_STATS = {
    "fire": ["tech_stat_damage", "tech_stat_energy", "tech_stat_fire_rate", "tech_stat_range"],
    "survival": ["tech_stat_armor_hp", "tech_stat_shield_capacity", "tech_stat_shield_recharge", "tech_stat_resist"],
    "mobility": ["tech_stat_speed", "tech_stat_speed", "tech_stat_warp", "tech_stat_energy"],
}

nodes = []
for tc, tree_enum, tree_zh, heading, b0zh, b1zh, b2zh, branch_codes, crest in TREES:
    start = text.index("### " + heading)
    nxt = text.find("\n### ", start + 4)
    if nxt < 0:
        nxt = len(text)
    section = text[start:nxt] if tc != "mobility" else text[start:text.find("\n### ", start + 4)]
    if tc == "mobility":
        # Stop before explanatory/follow-up level-3 heading if any; main table is all rows 1..25.
        pass
    seen = set()
    for line in section.splitlines():
        m = re.match(r"^\|\s*(\d+)\s*\|(.*)\|\s*$", line.strip())
        if not m:
            continue
        row = int(m.group(1))
        if row < 1 or row > 25 or row in seen:
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        if len(cells) != 5:
            continue
        seen.add(row)
        common = cells[1]
        branches = cells[2:5]
        if row <= 5:
            if common in ("—", "-", ""):
                raise ValueError(f"Missing common cell {tc} row{row}")
            name = cell_name(common)
            key = row == 5
            nid = f"CK-{tc}-5-0" if key else f"combat.{tc}.r{row:02d}.common"
            icon = "tech_" + crest[0] if key else COMMON_STATS[tc][row - 1]
            nodes.append({"id": nid, "tree": tc, "row": row, "branch": None, "branch_zh": "共通", "kind": "key" if key else "normal", "symbol": "★" if key else None, "name_zh": name, "effect": common, "icon_key": icon})
            continue
        for col, cell in enumerate(branches):
            if cell in ("—", "-", ""):
                continue
            name = cell_name(cell)
            is_key = row in (10, 15, 20, 25)
            if is_key:
                nid = f"CK-{tc}-{row}-{col}"
                symbol = {10: "★", 15: "★★", 20: "★★", 25: "◆"}[row]
                icon = "tech_branch_" + branch_codes[col]
                kind = "key"
            else:
                nid = f"combat.{tc}.r{row:02d}.c{col}"
                symbol = None
                kind = "normal"
                if tc == "fire":
                    icon = fire_stat(name, cell, col, row)
                elif tc == "survival":
                    icon = survival_stat(name, cell, col, row)
                else:
                    icon = mobility_stat(name, cell, col, row)
            nodes.append({"id": nid, "tree": tc, "row": row, "branch": [b0zh, b1zh, b2zh][col], "branch_code": branch_codes[col], "kind": kind, "symbol": symbol, "name_zh": name, "effect": cell, "icon_key": icon})
    if len(seen) != 25:
        raise AssertionError((tc, len(seen), sorted(seen)))

alchemy = [
    ("TS01", "精算描线", "normal", "tech_alch_precision"),
    ("TS02", "连锁直觉", "normal", "tech_alch_link"),
    ("TS03", "同调铭刻", "normal", "tech_alch_resonance"),
    ("TS04", "触媒亲和", "normal", "tech_alch_catalyst"),
    ("TS05", "余晖精算", "normal", "tech_alch_precision"),
    ("TS06", "精算余量", "normal", "tech_alch_precision"),
    ("TA01", "精料直感", "normal", "tech_alch_quality"),
    ("TA02", "特性增效", "normal", "tech_alch_traits"),
    ("TA03", "普适提纯", "normal", "tech_alch_quality"),
    ("TA04", "雾纹研读", "normal", "tech_alch_traits"),
    ("TA05", "融合精修", "normal", "tech_alch_traits"),
    ("TA06", "三相解析", "normal", "tech_alch_traits"),
    ("TW01", "工序熟稔", "normal", "tech_alch_automation"),
    ("TW02", "余热回收", "normal", "tech_alch_automation"),
    ("TW03", "库存调度", "normal", "tech_alch_automation"),
    ("TW04", "分装增效", "normal", "tech_alch_quality"),
    ("TW05", "终检打磨", "normal", "tech_alch_quality"),
    ("TK01", "元素调律", "key", "tech_key_element_tuning"),
    ("TK02", "星结赋形", "key", "tech_key_starlink_form"),
    ("TK03", "追加投入", "key", "tech_key_extra_slot"),
    ("TAK01", "四相心裁", "key", "tech_key_tetragon_heart"),
    ("TAK02", "深融定律", "key", "tech_key_deep_fusion"),
    ("TWK01", "自动调合", "key", "tech_key_auto_atelier"),
    ("TWK02", "定向校准", "key", "tech_key_directional_calibration"),
]
for nid, name, kind, icon in alchemy:
    nodes.append({"id": nid, "tree": "alchemy", "row": None, "branch": "炼金", "kind": kind, "name_zh": name, "effect": "", "icon_key": icon})

ids = [n["id"] for n in nodes]
assert len(nodes) == 219, len(nodes)
assert len(set(ids)) == 219
assert all(n["icon_key"] in valid_icons for n in nodes), sorted({n["icon_key"] for n in nodes} - valid_icons)
assert sum(n["tree"] == "alchemy" for n in nodes) == 24
for tc in ("fire", "survival", "mobility"):
    subset = [n for n in nodes if n["tree"] == tc]
    assert sum(n["kind"] == "normal" for n in subset) == 52, (tc, sum(n["kind"] == "normal" for n in subset))
    assert sum(n["kind"] == "key" for n in subset) == 13, (tc, sum(n["kind"] == "key" for n in subset))

payload = {"schema": 1, "node_count": len(nodes), "icon_library_count": len(valid_icons), "nodes": nodes}
OUT_JSON.write_text(json.dumps(payload, ensure_ascii=False, indent=2), encoding="utf-8")

def cs(s: str) -> str:
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'

lines = [
    "// <auto-generated> by tools/build_talent_icon_map.py from v0.4 6.3-6.5 and seedream-tech-manifest.json.",
    "// Art binding data only; the game UI is wired in a later slice.",
    "using System;",
    "using System.Collections.Generic;",
    "",
    "namespace AtelierIcarus",
    "{",
    "    public sealed class TalentArtBinding",
    "    {",
    "        public string NodeId, Tree, Branch, Kind, NameZh, Effect, IconKey, IconResource;",
    "        public int Row;",
    "    }",
    "",
    "    public static class AtelierTalentArtBindings",
    "    {",
    '        public const string ResourcePrefix = "AtelierIcarus.TechIcon.";',
    "        // Complete 41-illustration library: 40 bind to the 219 assigned nodes; tech_crest_alchemy is the alchemy branch header crest.",
    "        public static readonly string[] LibraryIconKeys = new[]",
    "        {",
]
lines += ["            " + cs(i["key"]) + "," for i in manifest["items"]]
lines += [
    "        };",
    "        public static readonly IReadOnlyList<TalentArtBinding> All = new[]",
    "        {",
]
for n in nodes:
    branch = n.get("branch") or ""
    lines.append("            new TalentArtBinding { NodeId=" + cs(n["id"]) + ", Tree=" + cs(n["tree"]) + ", Row=" + str(n["row"] or 0) + ", Branch=" + cs(branch) + ", Kind=" + cs(n["kind"]) + ", NameZh=" + cs(n["name_zh"]) + ", Effect=" + cs(n["effect"]) + ", IconKey=" + cs(n["icon_key"]) + ', IconResource=ResourcePrefix + ' + cs(n["icon_key"] + ".png") + " },")
lines += [
    "        };",
    "        private static readonly Dictionary<string, TalentArtBinding> ByNode = BuildIndex();",
    "        private static Dictionary<string, TalentArtBinding> BuildIndex()",
    "        {",
    "            var map = new Dictionary<string, TalentArtBinding>(StringComparer.Ordinal);",
    "            foreach (var b in All) map.Add(b.NodeId, b);",
    "            return map;",
    "        }",
    "        public static bool TryGet(string nodeId, out TalentArtBinding binding) { return ByNode.TryGetValue(nodeId ?? string.Empty, out binding); }",
    "        public static string IconResourceFor(string nodeId)",
    "        {",
    "            TalentArtBinding b;",
    "            if (!ByNode.TryGetValue(nodeId ?? string.Empty, out b)) throw new KeyNotFoundException(\"No art binding for talent node \" + nodeId);",
    "            return b.IconResource;",
    "        }",
    "    }",
    "}",
]
OUT_CS.write_text("\n".join(lines) + "\n", encoding="utf-8")
from collections import Counter
print("assigned", len(nodes), "nodes ->", len(valid_icons), "theme illustrations")
print("tree counts", dict(Counter(n["tree"] for n in nodes)))
print("normal/key", dict(Counter(n["kind"] for n in nodes)))
print("icons used", len({n["icon_key"] for n in nodes}))
print("wrote", OUT_JSON, OUT_CS)
