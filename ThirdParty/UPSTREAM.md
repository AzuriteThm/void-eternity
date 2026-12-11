# Infinity/Creating upstream

- Repository: https://github.com/Frollsy/infinity-creating
- Author credit: Bingshuang412（冰霜，QQ 昵称）
- License: MIT, Copyright (c) 2026 Frollsy
- Runtime license copy: [InfinityCreating-LICENSE.txt](../Assets/StreamingAssets/Notices/InfinityCreating-LICENSE.txt)

VE retains its required adapted components under `Assets/Vision/Runtime/IC`,
with the original copyright headers. The complete upstream Unity project is
not republished in this repository. The local `ThirdParty/infinity-creating/`
reference checkout is ignored by Git and is not required to compile VE.

For reference work, clone upstream locally:

```bash
git clone https://github.com/Frollsy/infinity-creating.git ThirdParty/infinity-creating
```

Do this only if that directory does not already exist. Earlier adaptations
were made from a locally supplied ZIP; its upstream commit was not recorded.
The committed VE adapters are the reproducible source for this release.

Retained upstream third-party notices: KuroakiGimmick timing/rendering/scoring
reference (WTFPL), Unity runtime terms, and GameMaker Old Film shader equations
by Xor. These notices do not relicense original vivid/stasis game content.
