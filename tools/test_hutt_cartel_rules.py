#!/usr/bin/env python3
"""Boundary regression tests for the agreed Hutt Cartel goodwill rules."""
def access(g):
    if g <= -50:
        return "hostile"
    if g >= 20:
        return "black_market"
    return "neutral_hiring"

cases = {
    -100: "hostile",
    -51: "hostile",
    -50: "hostile",
    -49: "neutral_hiring",
    -1: "neutral_hiring",
    0: "neutral_hiring",
    19: "neutral_hiring",
    20: "black_market",
    21: "black_market",
    100: "black_market",
}
for goodwill, expected in cases.items():
    actual = access(goodwill)
    assert actual == expected, f"goodwill {goodwill}: expected {expected}, got {actual}"
print(f"Hutt Cartel goodwill boundary tests passed: {len(cases)} cases")
