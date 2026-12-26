"""Simulate conditional XPath additions with pip install lxml. No game files needed."""
from copy import deepcopy
from itertools import product
from pathlib import Path
from lxml import etree as xml

patch = xml.parse(str(Path(__file__).resolve().parents[1] / 'Patches/GalacticCaravanStock.xml'))
items = ['SW_ForceCrystal','SW_Holocron','SW_ElectronicParts','SW_ResearchDroid']
def apply(doc):
    for op in patch.getroot():
        assert op.get('Class') == 'PatchOperationConditional'
        if doc.xpath(op.findtext('xpath')):
            match = op.find('match')
            assert match.get('Class') == 'PatchOperationAdd'
            for node in doc.xpath(match.findtext('xpath')):
                for addition in match.find('value'):
                    node.append(deepcopy(addition))

for mask in product([False,True],repeat=len(items)):
    doc = xml.XML('<Defs><TraderKindDef><defName>Caravan_Outlander_Exotic</defName><stockGenerators/></TraderKindDef><TraderKindDef><defName>Other</defName><stockGenerators/></TraderKindDef></Defs>')
    gen = doc[0].find('stockGenerators')
    for item in ['Foreign_Goods']+[k for k,exists in zip(items,mask) if exists]:
        node = xml.SubElement(gen,'li',Class='StockGenerator_SingleDef')
        xml.SubElement(node,'thingDef').text = item
        xml.SubElement(node,'countRange').text = '9~12'
    before = [xml.tostring(node) for node in gen]
    apply(doc)
    assert sorted(gen.xpath('li/thingDef/text()')) == sorted(['Foreign_Goods']+items)
    assert [xml.tostring(node) for node in gen][:len(before)] == before
    assert len(doc[1].find('stockGenerators')) == 0
    once = xml.tostring(doc)
    apply(doc)
    assert xml.tostring(doc) == once

for case in ['<Defs/>','<Defs><TraderKindDef><defName>Caravan_Outlander_Exotic</defName></TraderKindDef></Defs>']:
    doc = xml.XML(case)
    apply(doc)
    assert xml.tostring(doc).decode() == case
print("Caravan XPath OK — 16 starting inventories, repeat application and 2 absent-target cases")
