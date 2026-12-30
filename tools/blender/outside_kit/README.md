# Bringing an outside 3D model into the game

A model from the ARO 3D Studio, a free library or a modeller becomes an ordinary game asset, next to the built-in ones.

1. Put the file (`.glb`, `.gltf`, `.fbx` or `.obj`) in `outside_models/` at the top of the repository. Git ignores that folder: models are never committed.
2. Add an entry to `models.json`:

```json
{ "id": "ext_shop_corner_a", "kind": "buildings", "name": "Corner shop", "file": "corner_shop.glb", "sha256": "<sha256sum of the file>",
  "licence": "own", "heightM": 8.5, "turnDeg": 0, "tags": ["shops"] }
```

   `heightM` is the real height; the model is scaled to it. `turnDeg` turns its front to face the street. A model somebody else made also needs `author` and `page`, and one of the licences a sold game may use. Add `url` when a build machine must fetch the file itself.
3. `PYTHONPATH=tools/blender ARO_WORKSPACE=<folder> python -m outside_kit.build_outside --render <folder>` shows it; without `--render` it is built and checked, and `--catalog out.json` writes what `tools/cities/kit_catalog.py --kit outside out.json` puts in the game's list.
4. Place it: use its id in a city's plan (`L("ext_shop_corner_a", 1.0, "corner_shop")` in a building mix, or `c.landmark(...)` for one spot).

What happens to it: real size, on the ground, three levels of detail inside the game's limits, its colours and relief baked onto one texture per level, a solid box, the same checks as every other asset.
