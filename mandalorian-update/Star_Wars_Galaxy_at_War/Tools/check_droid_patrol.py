from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parents[1]
source = (root / 'Source/MobileDroid.cs').read_text(encoding='utf-8')
state = (root / 'Source/State.cs').read_text(encoding='utf-8')
checks = {
    'Patrol order exists': 'DroidOrder.Patrol' in source,
    'Patrol route is saved': 'swDroidPatrolPoints' in source and 'swDroidPatrolIndex' in source,
    'Patrol route uses reachable cells': 'Walkable(c)' in source and 'TryFindRandomCellNear(center, Map, 9' in source,
    'Patrol cycles waypoints': '(patrolIndex + 1) % patrolPoints.Count' in source,
    'Player can enable patrol from control menu': 'Начать патрулирование' in source and 'new FloatMenu(options)' in source,
    'All mobile armed roles auto-start patrol': 'Rules.MobileArmed(Role)' in source and 'DroidOrder.Patrol' in source,
    'Hostile settlement patrol includes combat droids and walkers': 'HostileSettlementCombatant' in source and 'Rules.MobileArmed(Role)' in source,
    'Utility and probe roles excluded by MobileArmed': 'public static bool MobileArmed(DroidRole role) => role == DroidRole.Combat || role == DroidRole.Walker' in (root / 'Source/Rules.cs').read_text(encoding='utf-8'),
    'Hostile combatants acquire and engage player targets': 'HostileSettlementCombatant' in source and 'Where(VisibleEnemy)' in source and 'foe.TakeDamage' in source,
    'Hostile combatants resume patrol after target disappears': 'desired = NextPatrolCell();' in source and 'order == DroidOrder.Patrol' in source,
    'Utility droids retain follow behavior': '? DroidOrder.Patrol : DroidOrder.Follow' in state,
    'Patrol goto job has finite expiry': 'order==DroidOrder.Patrol?300:150' in source,
    'Walker footprint still validated': 'new IntVec2(2, 2)' in source,
}
xml_count = 0
for path in root.rglob('*.xml'):
    ET.parse(path)
    xml_count += 1
failed = [name for name, ok in checks.items() if not ok]
print(f'Patrol checks: {sum(checks.values())}/{len(checks)}')
print(f'XML parsed: {xml_count}')
for name, ok in checks.items(): print(('PASS' if ok else 'FAIL') + ': ' + name)
if failed: raise SystemExit(1)
