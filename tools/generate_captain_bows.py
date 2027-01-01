#!/usr/bin/env python3
"""Generates crpg_captain_weapons.xml, the bows of captain mode bots, from the player bows of items/weapons.xml."""

import re
from pathlib import Path

MODULE_DATA_PATH = Path(__file__).resolve().parent.parent / "src/Module.Server/ModuleData"

ITEM = re.compile(r'^  <Item id="crpg_[^>]* Type="Bow".*?^  </Item>\r?\n', re.MULTILINE | re.DOTALL)
WEAPON = re.compile(r"^      <Weapon .*?^      </Weapon>\r?\n", re.MULTILINE | re.DOTALL)


def to_bot_bow(bow):
    bow = bow.replace('id="crpg_', 'id="captain_', 1)
    return WEAPON.sub(lambda weapon: weapon[0] if 'AutoReload="true"' in weapon[0] else "", bow)


with open(MODULE_DATA_PATH / "items/weapons.xml", encoding="utf-8-sig", newline="") as f:
    weapons = f.read()

header = weapons[:weapons.index("<Items>")]
newline = "\r\n" if "\r\n" in weapons else "\n"
bows = [to_bot_bow(bow) for bow in ITEM.findall(weapons)]
with open(MODULE_DATA_PATH / "crpg_captain_weapons.xml", "w", encoding="utf-8-sig", newline="") as f:
    f.write(f"{header}<Items>{newline}{''.join(bows)}</Items>")

print(f"Written {len(bows)} bows")
