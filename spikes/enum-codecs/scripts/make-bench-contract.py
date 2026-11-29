#!/usr/bin/env python3
"""Writes contracts/bench.yaml: deterministic enums of 3, 20, 100 and 500 members (#141 spike).

Values are kebab-case word combinations of varied length (5..40 chars) so that switch dispatch on
length and characters is exercised realistically; every value normalises to a distinct identifier.
"""
import pathlib
import random

WORDS = ("alpha bravo charlie delta echo foxtrot golf hotel india juliet kilo lima mike november oscar "
         "papa quebec romeo sierra tango uniform victor whiskey xray yankee zulu pending active closed "
         "archived shipped delivered returned on hold in transit backordered cancelled refunded").split()


def values(count, seed):
    rng = random.Random(seed)
    seen, out = set(), []
    while len(out) < count:
        value = "-".join(rng.choice(WORDS) for _ in range(rng.randint(1, 4)))
        identifier = value.replace("-", "").lower()
        if identifier in seen:
            continue
        seen.add(identifier)
        out.append(value)
    return out


def enum(name, vals):
    return f"    {name}:\n      type: string\n      enum:\n" + "".join(f"        - {v}\n" for v in vals)


root = pathlib.Path(__file__).resolve().parent.parent
sizes = {"Size3": 3, "Size20": 20, "Size100": 100, "Size500": 500}
body = "".join(enum(n, values(c, c)) for n, c in sizes.items())
body += """    Dog:
      type: object
      required: [name, breed]
      properties:
        name: { type: string }
        breed: { type: string }
    Cat:
      type: object
      required: [name, lives]
      properties:
        name: { type: string }
        lives: { type: integer }
    StatusOrPet:
      oneOf:
        - $ref: '#/components/schemas/Size3'
        - $ref: '#/components/schemas/Dog'
        - $ref: '#/components/schemas/Cat'
    StatusOrDog:
      oneOf:
        - $ref: '#/components/schemas/Size3'
        - $ref: '#/components/schemas/Dog'
    Order:
      type: object
      required: [a, b, c, d, e]
      properties:
        a: { $ref: '#/components/schemas/Size3' }
        b: { $ref: '#/components/schemas/Size20' }
        c: { $ref: '#/components/schemas/Size100' }
        d: { $ref: '#/components/schemas/Size500' }
        e: { $ref: '#/components/schemas/Size20' }
        list: { type: array, items: { $ref: '#/components/schemas/Size100' } }
        map: { type: object, additionalProperties: { $ref: '#/components/schemas/Size20' } }
        union: { $ref: '#/components/schemas/StatusOrPet' }
"""
text = 'openapi: 3.1.0\ninfo: { title: Enum benchmark, version: "1" }\npaths: {}\ncomponents:\n  schemas:\n' + body
(root / "contracts" / "bench.yaml").write_text(text, encoding="utf-8")
print("wrote contracts/bench.yaml")
