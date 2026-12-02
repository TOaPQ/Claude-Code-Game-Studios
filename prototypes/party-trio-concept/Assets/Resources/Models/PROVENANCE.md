# Model sources

## Made for this prototype (tools/make_models.py, Blender)
person, suitcase, bike3, wheel, drone, rotor, crate, counter, scanner, gate, bench, kiosk,
photo, shutter, plant, lamp, building_a, building_b.

Shapes were checked against these references (text and spec sheets; reference images could not be downloaded here):
- drone: DJI FlyCart 30 specs (https://www.dji.com/flycart-30/specs): four folding arms, 8 rotors, two batteries, winch.
- bike3: Wikipedia, Tandem bicycle (https://en.wikipedia.org/wiki/Tandem_bike): left timing chains, right drive chain, stoker bars on the seatpost ahead.
- counter: Robson check-in conveyor (https://www.robson.co.uk/products/baggage-handling/check-in-conveyor): weigh belt plus take-away belt, stainless bed.

## CC0 1.0 models (tools/import_cc0.py)
Converted from the optimised copies in the npm package `@netforge/asset-library-files` 0.2.0,
whose NOTICE lists each pack and where its CC0 licence was verified. No attribution is required; credited anyway.

| Our name | Source file | Original pack | Licence |
|---|---|---|---|
| person_a, rider | mini_male_a | Kenney, Mini Characters 1.0 (https://kenney.nl/assets/mini-characters) | CC0 1.0 |
| person_b, rider_b | mini_female_c | Kenney, Mini Characters 1.0 | CC0 1.0 |
| person_c | mini_male_b | Kenney, Mini Characters 1.0 | CC0 1.0 |
| person_d | mini_female_b | Kenney, Mini Characters 1.0 | CC0 1.0 |
| person_e | mini_male_d | Kenney, Mini Characters 1.0 | CC0 1.0 |
| person_f | mini_female_d | Kenney, Mini Characters 1.0 | CC0 1.0 |
| staff | mini_male_c | Kenney, Mini Characters 1.0 | CC0 1.0 |
| rider_c | mini_male_e | Kenney, Mini Characters 1.0 | CC0 1.0 |
| car, car_suv, car_hatch, car_van, car_taxi | sedan, suv, hatchback_sports, van, taxi | Kenney, Car Kit (https://kenney.nl/assets/car-kit) | CC0 1.0 |
| tree, tree_pine, tree_fat | tree_oak, tree_pine_tall, tree_fat | Quaternius via Poly Pizza (https://poly.pizza/u/Quaternius), per the package NOTICE | CC0 1.0 |
| rock, rock_tall, log, stump | rock_large, rock_tall, log, stump | Kenney Nature Kit or Quaternius, per the package NOTICE (its index does not say which pack) | CC0 1.0 |

Changes made: posed (idle or drive animation baked in), palette texture baked to flat colours, shirt or body colour
turned into the runtime tint, rescaled, tree greens deepened.

Own models added for the mountain road (tools/make_models.py): deer (galloping, antlers) and mountain (jagged cone with a snow cap).
