# ChatRelay kittens

Two original, warm-toned desk companions share a pose rig, a small notebook and an enamel star. **Apricot bonnet** has a smooth cream face and a long plush rim. **Cream kitten** has a short, two-tone pile over the face.

| | Rest | Work | Needs you | Done |
| --- | --- | --- | --- | --- |
| Apricot bonnet | ![Sleeping](../src/kitten/bonnet/rest.png) | ![Typing](../src/kitten/bonnet/work.png) | ![Asking](../src/kitten/bonnet/ask.png) | ![Celebrating](../src/kitten/bonnet/done.png) |
| Cream kitten | ![Sleeping](../src/kitten/pastry/rest.png) | ![Typing](../src/kitten/pastry/work.png) | ![Asking](../src/kitten/pastry/ask.png) | ![Celebrating](../src/kitten/pastry/done.png) |

## Rebuild the poses

Normal builds use the 18 checked-in PNGs. To edit or regenerate them, run [kitten.py](kitten.py) from the repository root in Blender 4.5 LTS. The script creates the geometry, strand curves, materials, lighting and poses from scratch. It resets the scene for each pose. Use a separate background process.

```powershell
blender --background --factory-startup --python-exit-code 1 --threads 4 --python art/kitten.py -- --out src/kitten --style bonnet
blender --background --factory-startup --python-exit-code 1 --threads 4 --python art/kitten.py -- --out src/kitten --style pastry
```

Add `--gpu` after the script separator to use an available OptiX device. For a quick study use `--out build/preview --poses awake ask work`. Each PNG is 256 × 256 with alpha. Keep pose names in sync with `scripts/Build.ps1` and the checks in `tests/DeskCases.cs`.

The companion changes poses only when enabled. The application does not install Blender, run Python or download artwork. The source and artwork are distributed under the [project license](../LICENSE).
