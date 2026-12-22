# Assets

**Free, highest quality, reputable sources.** Changed by the owner on
2026-09-29 from the brief's CC0-only rule — see PLAN.md §8. CC0 is preferred
when two candidates are equal; anything else is logged here with the
obligations its licence carries, and those obligations are met.

Every file used in this project is logged here with its licence, source URL,
the date it was fetched and what it is used for. Asset selection is delegated
to me; an asset whose licence is unclear is not used.

**Adobe tools are in scope** (owner, 2026-09-29): Mixamo through the owner's
Adobe ID, Photoshop 2026 and the rest of the installed Creative Cloud apps may
be used to create and process assets and textures.

## In the project

### Fonts — `Assets/_Project/UI/Fonts/`

All **SIL Open Font License 1.1**, from the official Google Fonts repository
(`github.com/google/fonts`), fetched **2026-09-30**. Each ships unmodified with
its `OFL-*.txt` beside it, and the licence travels with any build that uses it
(PLAN §12.4). TARGET.jpg's interface uses three faces, not one: a stencil for
the faction labels and group headers, a typewriter for the orders line, and a
condensed sans for card names — brief §7 says the image wins over the text.

| file | family | used for | sha256 |
|---|---|---|---|
| `StardosStencil-Regular.ttf`, `-Bold.ttf` | Stardos Stencil (Vernon Adams) | faction labels, headers — owner-approved OFL face, 2026-09-28 | `208b13d15387c282a1c0c439a8e4c38809243d15c361b31da440b25a7e4f39ae`<br>`6b15f50b1b358512d922b5f11937af17e90704587e1d7fb009f1715d2d5dfa74` |
| `BlackOpsOne-Regular.ttf` | Black Ops One | bold military stencil, candidate for `US / ARVN` | `282a825b5f294377387e3969f765408157dbea8da0f5d0aae68c6bc704b145b3` |
| `CourierPrime-Regular.ttf`, `-Bold.ttf` | Courier Prime | the orders line (typewritten field orders) | `72f793376f8e2841656bf21d77a5de010f2929bd6956a22ee848ad0c7eb978af`<br>`ff1f38786c849d1c41fa8e447960abdb2bd75fdfb0cfcdeb524fad65a5af3638` |
| `BebasNeue-Regular.ttf` | Bebas Neue (Dharma Type) | card names and numbers | `08e4623805102d819f58601e46e345648846075e363b2ceb23313c2d1c83ec73` |

### Sky — `Assets/_Project/Art/Sky/`

**Sunflowers (Pure Sky)**, Poly Haven, **CC0**. Original by Sergej Majboroda,
sky edits by Jarod Guest; 6550 K white balance, 23 EV captured, midday, partly
cloudy. Fetched **2026-09-30** from
`https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/16k/sunflowers_puresky_16k.hdr`
(page: `https://polyhaven.com/a/sunflowers_puresky`). The raw HDRIs are kept in
`SourceArt/polyhaven/` (gitignored, re-fetchable); what ships is baked from them
by `tools/blender/sky_bake.py` (sun placed at azimuth −125°, behind the camera's
left shoulder; image rotated −161.2°; exposure k 0.840).

Chosen because its clouds are cumulus in a
hazy blue, the reference's sky, and the sun is high (43°) so the light is
tropical midday rather than golden hour.

| file | what | sha256 |
|---|---|---|
| `sunflowers_puresky_16k.hdr` (source) | 16384 × 8192 HDR, 266 MB | `5ed829797dc1c5c555591135bb01e1ce2339f13b1627dcabf39616434bfc090d` |
| `sunflowers_puresky_1k.hdr` (source) | 1024 × 512, for previews | `39a18be788fda30e1b1929d4ebd78b5da14433a6e2271eff1928a35e481c5111` |
| `sky_window.png` | the visible window, az −32..32°, el −2..24°, 2560 × 1040 at 40 px/degree | `f7dd88246ced2275db0d6fc2a9c9c09e48c44bfe21961e6e9959e7ab3618929e` |
| `sky_full.png` | whole sphere, 1024 × 512, sun clamped | `5ade63bd00120a05de5d63043baf43fc7226f54cfd0d4f3b923c7c4dbc57fb87` |
| `sky.json` | k, window, sun direction and irradiance, 64 × 32 radiance grid | `8c177aede64e05e36c5f6f7116565f1640038f657948565fca88c0ade4452f30` |

### Ground — `Assets/_Project/Art/Terrain/`

Four scanned layers, all **CC0**, fetched **2026-09-30** as 2K PNG, packed by
`tools/art/terrain_pack.py` into one albedo (RGB + height in alpha) and one
normal per layer at 1024², crunched (quality 75). Raw downloads are in
`SourceArt/` (gitignored). In the WebGL build the eight maps are **3.7 MB**.

| slice | layer | source | scan | laid | albedo Y | URL |
|---|---|---|---|---|---|---|
| 0 | grass floor | ambientCG **Grass003** | 1.4 m | 1.6 m | 0.064 | `https://ambientcg.com/get?file=Grass003_2K-PNG.zip` |
| 1 | verge | ambientCG **Ground047** | 3.0 m | 3.0 m | 0.061 | `https://ambientcg.com/get?file=Ground047_2K-PNG.zip` |
| 2 | track | ambientCG **Ground103** | ~2 m (not published) | 2.2 m | 0.154 | `https://ambientcg.com/get?file=Ground103_2K-PNG.zip` |
| 3 | disturbed earth | Poly Haven **brown_mud_03** (Rob Tuytel) | 1.3 m | 1.5 m | 0.077 | `https://dl.polyhaven.org/file/ph-assets/Textures/png/2k/brown_mud_03/` (`_diff`, `_nor_gl`, `_disp`) |

**How they were chosen.** 97 candidates were measured (72 from Poly Haven, 25
from ambientCG) against the ground in TARGET.jpg: the track is tan-olive (hue
81–94, chroma 10–19) and the grass olive (hue 92–96, chroma 15–22). About 55
were compared on contact sheets. The finalists were viewed tiled 2 × 2 for
seams and repeats, then rendered in the frame and through the field glasses.
- **Grass003** is broad-bladed carpet grass, the Southeast Asian kind; it tiles
  seamlessly. It is dark (0.064) because a dense sward shades itself.
- **Ground047** is dirt broken by clumps of grass, which is what a verge is.
- **Ground103** is the closest match to the track (hue 77, chroma 16).
- **brown_mud_03** is dug clods; the craters and trench spoil need freshly
  turned earth.

**Rejected:**
- **Grass004** (from the plan's vetted set): lawn green, hue 114 at chroma 35.
- **Ground037** (from the vetted set): bright moss, albedo 0.30.
- **Poly Haven `grass_ground`**: tried first, as the grass floor. It is dry
  European lawn and rendered as sand.
- **Poly Haven `grass_path_3`**: tried as the verge. A broad bright blob repeats
  every tile.
- **Poly Haven `brown_mud_02`**: a dark grid shows at its tile edges.
- **Red laterite scans** (`red_laterite_soil_stones`, `red_mud_stones`,
  `red_dirt_mud_01`): hue 48–60, redder than anything in the reference.

| file | sha256 |
|---|---|
| `Grass003_2K-PNG.zip` (source) | `82a1db5a546134d06b99c564ef20836828239cd9264dc6995f33cb81242d938f` |
| `Ground047_2K-PNG.zip` (source) | `742a44e6f25e85a2ba135e5bd95c97e15414e79b8e0d8f420a26ce32c61b3bce` |
| `Ground103_2K-PNG.zip` (source) | `91dee59d83707a47d5c641ef193eac2473cffb7952df45bc2916aff63306acf3` |
| `brown_mud_03_diff_2k.png` (source) | `ae08382a69e1e3186e08fbf53d467d8a4e1ca7b700db2e6981e563e2109d1e16` |
| `brown_mud_03_nor_gl_2k.png` (source) | `bdfbef99813e714883271d1d1a92cd5790e22bd9c8bf54318a4d489cdc60aa3c` |
| `brown_mud_03_disp_2k.png` (source) | `fac05fffc977b0b2c522660532aac6cbb541471936caa216e03b409073c6977d` |
| `ground_0_grass_floor_albedo.png` | `50297f88d69bc7c24f54bb5ebe511e90995d2147af58daaafb53e260e7e83652` |
| `ground_0_grass_floor_normal.png` | `3ce82d4a75c41e4b46230a00479e1b16faa6daa0a1523f9ffffc5ed2d24afcf2` |
| `ground_1_verge_albedo.png` | `aa5e4b21f1fa6067baedeaecdb434d6cf669c868a2b608af3573eda70213a943` |
| `ground_1_verge_normal.png` | `67f13de261acb1e3d62c80798e96ce59daf56f2a96e55eb72dede2463e851cdc` |
| `ground_2_track_albedo.png` | `a34d1024ef6092f689020fe9a4fbc71f46bcf0a5ba064424834aa2799bc72993` |
| `ground_2_track_normal.png` | `615abea38cbecac061cb35483a28f0d1f18e0ac03b89408f5e577328f263e9f8` |
| `ground_3_disturbed_earth_albedo.png` | `418a06647f450156440b7a39c1152d5a4399161eb9843f5c9d70d0b712f5b5e6` |
| `ground_3_disturbed_earth_normal.png` | `b8a71bcc585081f49057f900020c5aa3bd673c2f888c7a329c5a2391482ccbda` |

### Plants — `Assets/_Project/Art/Plants/`

Scanned Poly Haven models, all **CC0**, fetched **2026-09-30** as 2K glTF from
`https://api.polyhaven.com/files/<id>`. `tools/blender/plant_bake.py` bakes them
into billboard atlases. Every variant is rendered by Cycles from the game's view
(orthographic, 6° down) into these maps:
- albedo and coverage;
- the normal, in the bake camera's frame;
- ambient occlusion;
- **sunlit**: cos × visibility under the game's own fixed sun, from sky.json.

The game lights them with its own sun and sky, so the triangle count of a source
costs nothing at runtime. A 3.9 M-polygon tree is one quad. All eight atlases
come to **2.3 MB** in the WebGL build (crunched).

| species | Poly Haven id | authors | variants | source polygons | laid in the game as |
|---|---|---|---|---|---|
| fern | `fern_02` | Rob Tuytel, Rico Cilliers | 4 | 784–2,384 | foreground and understory, 0.45–2.4 m (bird's-nest fern) |
| calathea | `calathea_orbifolia_01` | Rob Tuytel, Rico Cilliers | 5 | 1,802–5,904 | foreground, understory |
| anthurium | `anthurium_botany_01` | Rob Tuytel, Rico Cilliers | 6 | 7,664–15,808 | foreground, understory |
| pachira | `pachira_aquatica_01` | Rob Tuytel, Rico Cilliers | 4 | 5,091–28,105 | treeline edge, saplings, 1.2–5.5 m |
| ficus | `potted_plant_01` (pot, pebbles removed) | Rico Cilliers | 1 | 113,908 | treeline edge, scrub |
| aroid | `potted_plant_02` (pot, soil removed) | Rico Cilliers | 1 | 10,692 | occasional scrub plant (a cultivated, variegated form) |
| island_tree | `island_tree_01`, `_02` | Rob Tuytel, Rico Cilliers | 2 | 1.07–1.60 M | the lower storey of the treeline |
| jacaranda | `jacaranda_tree` | Rob Tuytel, Rico Cilliers | 1 | 3.86 M | canopy trees, the broad umbrella crowns |

**Rejected:**
- **`shrub_02`**: sparse and willow-like, with only 4–7% coverage.
- **`island_tree_03`**: its mesh carries a patch of sand at its foot.
- **`weed_plant_02`** (7.5 cm) and **`nettle_plant`** (22 cm): too small to read
  from this camera.
- **`grass_medium_02`**: tufts of 16–40 cm, where elephant grass is 2–4 m.
- Nothing on Poly Haven is a palm, bamboo or banana.

**Grass, built from scanned blades** (nothing scanned is tall enough). The
blades are ambientCG **CC0** foliage atlases, fetched **2026-09-30** as 2K PNG
from `https://ambientcg.com/get?file=<id>_2K-PNG.zip`.
`plant_bake.py` finds each blade in an atlas by labelling its opacity, then
builds clumps of curved strips textured with those blades. They lean and droop
more at a clump's edge than at its heart.
- **elephant_grass**: 6 variants, 2–3.1 m, from Foliage001 and Foliage008
  blades, with Foliage002 seed plumes above.
- **grass_tuft**: 6 variants, 0.45–1 m, from Foliage001, Foliage008 and
  Foliage005 (including its dry blade).
- **Rejected:** Foliage006's lime green (albedo G 0.27) is a lawn's colour.

| source | sha256 |
|---|---|
| `Foliage001_2K-PNG.zip` | `32121763ebc2a1adca7ea64dbeb20ee759ea101bc79f6a066cbc2d39ae1dfdaa` |
| `Foliage002_2K-PNG.zip` | `33cabe1ad1f21d9fcecbc55f80cbe5ae7ce365a0eee240643b628dd26a5e49a1` |
| `Foliage005_2K-PNG.zip` | `0bb1a252473d9d349d5dc14e4cb6895b34f4647617bf88b5540c059855bddb1e` |
| `Foliage008_2K-PNG.zip` | `9d09de2c1cc96b818485984e1f6fcacaf11c4119b28f988689cf6c5d82fad98b` |

**Coconut palm, built** (the fallback below, used while the Sketchfab palms
wait for a login):
- **Trunk:** Poly Haven **`palm_tree_bark`** (Dimitrios Savva, photography;
  Rico Cilliers, processing; **CC0**; 1.3 m scan), fetched 2026-09-30 as 2K PNG.
  Grey, ringed by leaf scars, which is exactly a coconut trunk.
- **Leaflets:** Foliage008's scanned blades.

`plant_bake.py` builds four variants, 13.8–16.1 m of trunk. Each has:
- a trunk that leans and curves, swollen at the foot;
- 20–22 fronds at golden-angle spacing, arching and drooping, with leaflets
  hanging from both sides in a V;
- 2–4 dead fronds, browned from the same scan;
- a bunch of nuts.
They are laid in the game at 10–14 m.

| file | sha256 |
|---|---|
| `palm_tree_bark_diff_2k.png` (source) | `5ecba9e0d2179b5f0fb553f7ddfc8092e0596162aeeeebbe1cc2c4f55f2856d4` |
| `palm_tree_bark_nor_gl_2k.png` (source) | `8aace15f59844d98825b3623edfa22d47f7d14fa772d1df448e1a0d5a9eebeca` |

**Bamboo, built** (the fallback, like the palm). Clumping Bambusa, the kind
that walls a Vietnamese village. The sources are ambientCG **CC0**, fetched
2026-09-30:
- **Culms:** **Bamboo001A** (a scanned wall of culms, 1.3 m). One culm's lit
  middle is wrapped round each tube, and the scan's own nodes ring it about
  32 cm apart.
- **Leaves:** **LeafSet013** (scanned lanceolate leaves).

Both scans are yellowish. As baked they came to albedo 0.25 where every other
plant is 0.07–0.12, so the bake darkens them and shifts them toward green: 0.134.

Four variants, 26–42 culms each, leaning out and arching over, with 24–40
branches per culm carrying drooping fans of 10–18 leaves. They are laid at
8–12.5 m, more of them toward the firebase end.

| source | sha256 |
|---|---|
| `Bamboo001A_2K-PNG.zip` | `fd85855288754f41048d81f92c7ff50d2c67ff8ceee0a3a88f738055b8d3b265` |
| `LeafSet013_2K-PNG.zip` | `51ab47b0e2bb8070ea26fc14e1e47ec3b9a869907302f766c032c0f6583b2752` |

**Palms, bamboo, banana, elephant ear: the preferred sources need a login.**
These were surveyed on Sketchfab through its public API (downloadable,
commercial use allowed, sorted by likes), and the thumbnails were compared.
Downloading needs the owner's Sketchfab account (PLAN §12.14: the owner's
browser). All are **CC-BY 4.0**: attribution in the credits.

| use | model | author | faces | uid |
|---|---|---|---|---|
| coconut palms (a grove of curved trunks) | Realistic Palm Tree 2 Free | Next Spring | 60,764 | `d05c8ffb6ec64a7184c4b673e21f7224` |
| coconut palm | Coconut Palm | evolveduk | 7,432 | `26e787f2ff2e4c0fb004c3b0210805a3` |
| palms, banana, monstera | Tropical Plants Pack M02P | MozzarellaARC | 46,575 | `2f093afb792742438f0f7ba7eaab90f0` |
| bamboo | Free Bamboo Set | JonhGillessen | 37,834 | `e9f9fa5397814f81bf85ad06acf5bf30` |
| elephant ear (Alocasia) | Elephant Ear Plant | BANDANNA | 1,514 | `9cd6cf1553844d4999530f8916991cef` |
| banana | Banana Plant | evolveduk | 4,402 | `85695b82c7ba4b3497a663616cc3bf25` |

The fallback needs no login: build them in Blender from ambientCG's CC0 scanned
leaf atlases. Foliage008's long blades serve as palm leaflets, LeafSet013's
lanceolate leaves as bamboo, Foliage001, 006 and 002 as grass blades and
plumes, and ambientCG `Bamboo001`/`002` as culms. These will be logged here when
they are used.

| source (glTF + bin) | sha256 |
|---|---|
| `fern_02` | `a2b165d3bf54cc93072be481aaff28479cfff6cc662383922baa5e4896848190` |
| `calathea_orbifolia_01` | `4b493b62c6de7498fe5a332d45da59eafc1ce3a41e8b082b717c8fcd38dbe3a0` |
| `anthurium_botany_01` | `6eb0953be25812cf03c07a648fa353c77f3076191563eb27ef148e48886280ab` |
| `pachira_aquatica_01` | `a1e14d1284f1530082be8fd33489aa6c5ff8392da566b94b3dd06243c3ade4ec` |
| `potted_plant_02` | `71261d7f603c9a80ef3ee3f9e3796cdb5f3ba8eadffc625b22f609bdcbe59f59` |
| `potted_plant_01` | `adb58e313bb17c140e58348fc71db0923fdf97d8b1c30b364d57b1e26408d967` |
| `island_tree_01` | `f7992c461094ab8592e556851614cf0cd4ed097e046f762f7797d4b17c623de2` |
| `island_tree_02` | `aa2928da4f9c5b12cb51631ef10fe7546648cfe628d34f4947e5f873a0c74945` |
| `jacaranda_tree` | `c34c3711074f3348f740425ddd4c944326835d5ed9291c760229eb9ca5529539` |

Re-baked 2026-12-21 at 112 texels a metre (56 before): the owner, on the Razorback's battle view, "looks very low
quality", and "keep it all the same" (PLAN §12.163). Same sources, same seeds; 4096 atlas.

### The Razorback's limestone — `Assets/_Project/Resources/Rock/`

The cliff and the fallen blocks, in place of the face made in code (PLAN §12.163). ambientCG **CC0**, fetched
2026-12-21 (the owner: "add textures", on the soldier's view of the cliff; and the yes to CC assets of 2026-12-16).
Packed by `tools/art/cliff_pack.py` into one 1024 albedo and one normal map, tiled every 3 m (341 texels a metre, the
ground's verge):
- **Rock051**, grey bedded cliff rock: the limestone.
- **Rock057**, the same rock under moss: laid over Rock051 in soft patches, about a fifth of the face.

| source | URL | sha256 |
|---|---|---|
| `Rock051_2K-PNG.zip` | `https://ambientcg.com/get?file=Rock051_2K-PNG.zip` | `251b3c43a21671b6b033c1a1d3a662806a0e5fc983f24a87bf1b5a76024d0e98` |
| `Rock057_2K-PNG.zip` | `https://ambientcg.com/get?file=Rock057_2K-PNG.zip` | `35951e1c6117db30399493484b45d5de374a488db7e1597d6856cc1ad68cc0f7` |

### Mountains — `Assets/_Project/Art/Mountains/`

**The real Chu Pong massif**, from **SRTM elevation data (public domain,
NASA/USGS)**. It was read through the **AWS Open Data "Terrain Tiles"**
(terrarium encoding), fetched **2026-09-30**: zoom 13, tiles x 6541–6552,
y 3778–3788 (132 tiles, 4.2 MB, about 18.6 m a sample), from
`https://s3.amazonaws.com/elevation-tiles-prod/terrarium/13/<x>/<y>.png`.
No login is needed. The raw tiles are in `SourceArt/terrain/` (gitignored).
Attribution kept in the credits: *"Terrain data: SRTM (NASA/USGS), via AWS
Terrain Tiles"*.

`tools/art/mountains.py` renders the view from **LZ X-Ray** (13.567°N,
107.717°E), the landing zone of November 1965 in the Ia Drang valley at the
massif's eastern foot, looking along a heading of **262°**.
- **Choosing the view:** skylines from nine candidate viewpoints and headings
  were rendered and compared. From here the massif stands at 6–8°, where the
  reference's peaks stand at 5–9°; from 4–8 km east it sinks to 2–3°. So there
  is no vertical exaggeration.
- **The grid:** a fan of 240 rings × 720 columns, 0.9–22 km out, ±25° about
  the heading.
- **Detail:** 7 m and 2.5 m of noise below the data's own resolution.
- **What ships:** the heights only, as float16 (`mountains.bytes`, 346 KB). The
  game builds the mesh at load.

| file | sha256 |
|---|---|
| `mountains.bytes` | `9397666d04ed41c86c3194cf9dd879bb7c81e9562b861c0a8506e4fa2aba6028` |

### Soldiers (interim): removed 2026-10-02

The baked sprite soldiers (`Assets/_Project/Art/Soldiers/`: two atlases a
side and their layouts) left the project in the code review of 2026-10-02
(`Docs/CODE-REVIEW-2026-10-02.md`, PLAN §12.23): nothing had drawn them since
the 3D men of the next section. They are in git at `c4315d8`. What follows is
kept because the 3D men's interim clips (`soldier_poses.fbx`) are made from
the same poses and the same motion capture.

**Our own work:** the earlier build's rigged soldiers, from its
`pipeline/build_soldier.py`. They are an MPFB2 (MakeHuman) body, **CC0**, on
MPFB2's 53-bone `game_engine` skeleton, with kit and weapons modelled by that
pipeline. They are copied into `SourceArt/soldiers/` (gitignored).
`plant_bake.py` poses the rig per frame and bakes the frames like the plants:
- **Frames:** stand, kneel, prone, two dead, three aims, and the motion-captured walk, run, crouched walk and idle below; three aims (standing, kneeling, prone: rifle to the shoulder by two-bone IK, pointed along the rifle's own measured axis).
- **View:** three-quarter view facing right; the VC are mirrored to face left.
- **Posing:** rotations about the figure's own axes.
- **Uniform correction:** the US uniform texture bakes at albedo 0.008. It is
  re-coloured to OG-107 olive drab (the old palette's hue) at 0.085, keeping
  the fabric's pattern.

**Motion: the CMU Graphics Lab Motion Capture Database**
(`mocap.cs.cmu.edu`), in B. Hahne's BVH conversion from
`github.com/una-dinosauria/cmu-mocap`, fetched 2026-09-30. The terms: *"free
for use in research projects. You may include this data in commercially-sold
products, but you may not resell this data directly, even in converted
form."* That is permitted under the owner's 2026-09-29 rule; PLAN §8 names it
the fallback while Mixamo is blocked. The raw BVH files are in
`SourceArt/mocap/cmu/` (gitignored). What ships is our baked sprites.

`plant_bake.py` retargets them onto the soldier's hips, legs, spine and head;
the arms keep the rifle. For each bone it takes the rotation relative to the
take's T-pose, turned so the performer's average heading becomes the
soldier's, and damps the torso where a clip leans too far for a man with a
rifle. It cuts one gait cycle from the steady middle of the take, left heel
ahead to left heel ahead, and records its stride.

| clip | CMU take | frames | stride | cycle | sha256 |
|---|---|---|---|---|---|
| walk | 16_15 "walk" | 16 | 1.10 m | 1.16 s | `7459cd4be169477b4e2c629075a9cde9436e37a87cdf4e774574400f4ec942d8` |
| run | 16_36 "run/jog" | 12 | 1.84 m | 0.80 s | `bc99c89352df21f9fed601b4529f430e364c174b6e87527144b6143e04005caf` |
| crouch | 136_09 "walk crouched" (torso at 45%) | 12 | 0.98 m | 1.27 s | `f958ad4cfc516b025da94eb1085b7ded2f34e0fad2c0520fb554a29794b28c33` |
| idle | 137_28 "normal wait": its stillest 3 s by foot travel and hip turn (torso at 60%) | 8 | — | 3 s | `10ee250f5676265860a4fa4bad8c5d74af7116c038f9fea998e1bbd7f4d395ad` |

| file | sha256 |
|---|---|
| `us_rifleman.glb` (source) | `ff0cd3c3388ae6ede5bbea97e0f40fea93043e33831356a61737d9a89d652b40` |
| `vc_guerrilla.glb` (source) | `2722ca1736956df6db650c30dee512d957050798a878125a56c4ec820f6b06a8` |

### Soldiers (3D) — `Assets/_Project/Art/Soldiers3D/`

**Our own work on CC0 parts.** Three men a side, built by
`tools/blender/soldier_body.py` and made into skinned FBX for Unity's Humanoid
avatar by `tools/blender/soldier_rig.py` (PLAN §12.3).

- **Body:** MPFB2 (MakeHuman, CC0) base mesh and `game_engine` skeleton, the
  skeleton **fitted to the body** (the body's shape baked before the rig goes
  on, and the detailed helpers on: without both, every body got the default
  human's skeleton, the head joint 10 cm low).
- **Clothes, footwear, eyes, skin:** the **MakeHuman system assets**, CC0,
  `https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip`
  (fetched 2026-10-01, 281 MB, sha256
  `b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107`; kept in
  the git-ignored `SourceArt/makehuman/`). Used: `male_casualsuit01` (shirt
  and trousers), `shoes03`, `shoes04`, eyes `low-poly`, skins
  `young_caucasian_male`, `young_caucasian_male2`, `young_african_male`,
  `young_asian_male`, `middleage_asian_male`.
- **Colour:** the cloth keeps its own weave and folds (its luminance) under
  the palette's colour: OG-107 at 0.083 (US), black cotton 0.033 (VC), khaki
  green 0.10 (the NVA regular). Skins are gained down to men who live
  outdoors (0.17-0.20; the Black soldier's 0.085).
- **Kit:** helmet, webbing, flak vest and rifle carried over from the earlier
  build's models (`us_rifleman.glb`, `vc_guerrilla.glb`: our own work),
  refitted to each body bone by bone; the conical hat is modelled here.
- **Baked** by Cycles into one 2048 atlas a man (shipped 1024 colour, 512
  normal and mask); **9,000 triangles**; the rifle rigid on the right hand.

| man | what he is |
|---|---|
| `us_a` | rifleman in a flak vest (the calibrated body, 1.87 m with his helmet) |
| `us_b` | a bigger Black soldier, no flak vest |
| `us_c` | slighter and younger, in a vest, his fatigues newer |
| `vc_a` | guerrilla in black cotton and a conical hat |
| `vc_b` | older and stockier, black cotton, sun helmet |
| `vc_c` | NVA regular: khaki green, sun helmet, boots |

**Interim clips** (`soldier_poses.fbx`): the sprite bake's poses and its four
CMU takes (the table above) as keyed actions at 30 fps; kept as the fallback
for any role Mixamo's clips do not fill. Same CMU terms: the converted data
ships inside the game, never on its own.

| file | sha256 |
|---|---|
| `soldier_poses.fbx` | `59ca1195738177895d3cbf7b5dd59b58851b68e8267de8b6b3b7985b9357b5fd` |
| `soldier_us_a.fbx` | `c1e7c4b95078cf4cdcab176523d6224d5bd6131ccd11be0016b8c6d5f571124c` |
| `soldier_us_b.fbx` | `29cd080b19d4d5f6ec4b2957ce16db0ed7efc534bb03ff8325fe3806955865ba` |
| `soldier_us_c.fbx` | `be45c0c0f8d9ad71aacccd220584cfcc097bb35295fe8b774301ebc6dee477f6` |
| `soldier_vc_a.fbx` | `4a45c0ad52da2bdecfaa70d09faa0cb528df112cc3ca1505e4aacd1a15d2db70` |
| `soldier_vc_b.fbx` | `01df73b2e6b9e5b9f083a392c882acaa248acc8d849365031273e305b37df911` |
| `soldier_vc_c.fbx` | `a59d9340325d5ec0c8230a66a1d18ababdec37f43030c0c62199066bd067ea35` |
| `soldier_us_a_albedo.png` | `fa95f402b3ce2af8f7190f2192c578620d2007fb94e29c1d82cc800b16779136` |
| `soldier_us_b_albedo.png` | `110744e722298cf0a0c19bab57eae53c54df3aacdb880ff47d0c5a320ac7cb73` |
| `soldier_us_c_albedo.png` | `87abbf6410c85940fdd985eef30a63b4ba019acca8aa47fdcb02bc6ff7f6a146` |
| `soldier_vc_a_albedo.png` | `ffebc588c564fd93c8274e211186c2518e6f39e5264069deb4d9a4444dd48e3a` |
| `soldier_vc_b_albedo.png` | `fd71fbd9c1df872148240fe726a8bc48d349c4564f989c898c04f4d3e6b41618` |
| `soldier_vc_c_albedo.png` | `fce32e7f25c953d9b013f101ece68794da2322bedf3ad380b4cb2438267699b3` |
| `soldier_us_a_normal.png` | `cf3d43ae104eafadbae026630093751022f9580454c4940c16f94b9eafe0d3cb` |
| `soldier_us_b_normal.png` | `b1f80bae0bc01e8bc815fb922b1897835c174387f3cc9326d8c70db0e2ca8e8b` |
| `soldier_us_c_normal.png` | `b91739856a50003f48b324e50960d7e6c3301fa12bdf877abb2dd6072f5d10fb` |
| `soldier_vc_a_normal.png` | `a8a93d3d7c4797c285ba38b95867735e22d6050cb0626e0da0e89e864684fe50` |
| `soldier_vc_b_normal.png` | `45f9c0a41565cbf5f2285c4161bdda934ff4ed405ca363315b18ce6ed767e369` |
| `soldier_vc_c_normal.png` | `e7e7d7558321a5fab46daab15118dbbbcd5d0afb74e580a0f78ca103e092adea` |
| `soldier_us_a_mask.png` | `c81dcb5b6f9d333edcedc2e8b61c39f2e1d26b8597bcd41413e3933a13bde78f` |
| `soldier_us_b_mask.png` | `04f432c793e77629a0d0caf9ce070d58a4ea1875a2c7e457f5b4d80e613f034c` |
| `soldier_us_c_mask.png` | `21dc2079d40484a0b9cb22c88ac417e337f6018b86fc567753622fc63d429e07` |
| `soldier_vc_a_mask.png` | `843d8de04d1b1561f2e1e4bc8d51f3be34229316f575edf97dadb31d4bbb61e7` |
| `soldier_vc_b_mask.png` | `058c45c504e073a113408f777833c7d2aa9e2b8d97a3675d103ef39c61d4a6e6` |
| `soldier_vc_c_mask.png` | `565c41b43cf4353e0c41a600496aa47faadeeb52aba5835e21b09565d2079365` |

### Mixamo — `Assets/_Licensed/Mixamo/` (git-ignored)

**Adobe Mixamo**, through the owner's Adobe account in their browser (owner's
decision 2026-09-30; the files approved by name 2026-09-30). Mixamo's terms
allow its animations in games, royalty-free; the files themselves are not to
be redistributed, so they live in the ignored `Assets/_Licensed/` (their
`.meta` files, which hold only import settings, are committed). Exported as
*FBX for Unity*, 30 fps, without skin, no keyframe reduction, on the account's
primary character (Remy: Mixamo's standard skeleton, retargeted by Humanoid
onto our soldiers). Each file is named by its role in `SoldierBuilder.Mixamo`.

All 77 clips the game uses are downloaded, two more are wired (the prone
shuffle, 2026-12-03), and eighteen are on disk unwired (the two rows at the
end of this table):
44 on 2026-09-30 and 2026-10-01
(27 singles, and 17 of the Pro Rifle Pack's 49 motions, exported clip by clip:
the pack's own export fails; its turns, jumps and strafes were left), four
for Fieldcraft on 2026-10-01, thirteen on 2026-10-09 for playtest 9, nine
on 2026-10-10, and one more that day for the watchtower. (A second was
fetched with it and is not yet used: `ladder_top`, "Climbing To Top:
Climbing Up A Ladder To Standing", for a man stepping off the ladder onto
the platform; sha256 `2f6e3987e695e258…`.) And on 2026-10-14 two for the radio
man; one is used. On 2026-10-15 four, for the medevac's crew, a man in the
air and the river; and on 2026-11-27 seven, for LZ X-Ray's knoll and the
trenches, of which one is used.

| group | roles (Mixamo clip) |
|---|---|
| standing | `rifle_idle`, `rifle_idle_aim`, `rifle_walk` (1.60 m/s on our man), `rifle_run` (4.00), `rifle_sprint` (6.04), `rifle_walk_back`, `rifle_run_back` (Pro Rifle Pack: idle, idle aiming, walk/run/sprint forward, walk/run backward) |
| crouched | `kneel_idle` (Rifle Kneel Idle), `rifle_crouch_idle`, `rifle_crouch_aim`, `rifle_crouch_walk` (1.73), `rifle_crouch_walk_back` (Pack), `kneel_aim` (Rifle Kneel To Aim) |
| prone | `prone_idle`, `crawl` (Prone Forward, 0.20), `prone_fire`, `prone_reload` |
| transitions | `stand_to_kneel`, `kneel_to_stand`, `kneel_to_prone`, `prone_to_kneel` (Rifle ...), `crouch_to_prone` |
| fire | `fire`, `fire_b` (Firing Rifle, standing x2), `fire_walk`, `fire_crouch_walk` (Firing Rifle while walking / crouch walking) |
| reactions | `flinch` (Rifle Shielding Face), `hit_back` (Rifle Hit To Back), `kneel_hit` (Rifle Kneel Hit To Back), `prone_hit` (Rifle Prone Hit Reaction), `reload` (Reloading), `grenade` (Toss Grenade) |
| deaths | `death_front_head`, `death_right`, `death_back_head`, `death_back`, `death_front`, `death_crouch_head` (Pack); `death_rifle` (Rifle Death), `death_fall_back` (Falling Back Death), `death_backwards` (Dying Backwards), `death_blast` (Flying Back Death), `death_run` (Rifle Run To Dying), `prone_death` |
| fieldcraft (fetched 2026-10-01, owner's OK the same day) | `melee_stab` (Bayonet Stab), `melee_slash` (Slash Advance), `trench_in` (Jump Down: "Rifle Jump Down"), `trench_out` (Climbing Up Wall). sha256 starts: `melee_stab` 8658dde2e4dce16d, `melee_slash` d394a05e0836035a, `trench_in` de5a087ff1037816, `trench_out` f653a1d3d89b6ecd |
| playtest 9 (fetched 2026-10-09, on the owner's word the same day: "do the mixamo batch next") | walks for the march, each man his own: `walk_waist` (Walk With Rifle: "Walking With Rifle At Waist Level", 1.19 m/s on our man), `walk_waist_b` (the same clip's "3 Cycle", 1.17), `walk_aim` (Walking: "Walking While Aiming Rifle", 0.91; a squad's point man). Walks for the double: `walk_quick` (Walk With Rifle: "Quickly Walk Forward With Rifle", 2.37), `crouch_run` (Crouched Run: "Running Crouched With Rifle", 2.65), beside `rifle_walk` (1.80). From a knee: `kneel_reload` (Reload: "Reload Rifle While In Crouch Position"), `kneel_grenade` (Throw Grenade: "Throwing Grenade While Crouched"; imported left for right, so the free hand throws, and started past the pin). Deaths: `death_fall_forward` (Falling Forward Death), `death_left` (Standing React Death Left), `death_knees` (Dying: "Dying Shot To The Chest Falling On Two Knees"), `death_blast_fwd` (Dying: "Explosion From Behind"), `death_run_flat` (Fall Flat: "Falling Flat On Face From A Hit To The Back While Running"), `death_crouch` (Crouch Death). Not fetched: rifle turns (a man turning where he stands steps round with his walk; nothing in the game would play a turn clip yet). sha256 starts: `walk_waist` 7282faf31b3e8ff9, `walk_waist_b` 04708f380760ba5d, `walk_aim` b95cd46534770c98, `walk_quick` 01e469c3d3334c56, `crouch_run` 4b29f8ecbc8cc7fe, `kneel_reload` 66cde47e15fd80be, `kneel_grenade` 15b0b3b7d606be7f, `death_fall_forward` 6a6ecada9b058b5c, `death_left` e5122fda61c5cbca, `death_knees` 94e10fe760f01e22, `death_blast_fwd` 048820e5a35e018f, `death_run_flat` 02672426580e9c94, `death_crouch` fc0e560b0836cd3c |
| what a man does besides (fetched 2026-10-10, on the owner's word the same day: "focus on adding animations (mixamo still open) to make it as realistic as possible") | `blast_fall` (Fall Over: "Frantically Fall Over With Rifle"; a man a burst knocks over and does not kill), `rub_eyes` (Rifle Rubbing Eyes: "Rifle Rubbing Debris From Eyes"; one a little further off), `dodge` (Dodging: "Dodging While Holding Rifle") and `kneel_hit_b` (Hit Reaction: "Hit Reaction From Rifle Crouched"): a second flinch on his feet and from a knee; `dive` (Run To Dive: "Diving From A Run Pose"; going to ground at a run); `signal_follow` and `signal_stay` (Military Signaling: "Follow" and "Stay Back" While Crouched); `idle_look` (Rifle Idle: "Rifle Idle Looking Around") and `idle_inspect` (Inspecting: "Looking At Rifle"). The fall and the dive keep their travel in the root, so they happen where the man is. Fetched and thrown away the same day, the files deleted: Rifle Punch (it came in facing a quarter turn off) and Writhing In Pain (a wounded man on his back; it would need the body held where its death left it). sha256 starts: `blast_fall` f34fed9047b42687, `rub_eyes` 3329da0c420335f4, `dodge` 57e893c74cb0438a, `kneel_hit_b` 68f10f26c5c1f8b3, `dive` 6eece194538e4618, `signal_follow` 6eba68709efe3a7b, `signal_stay` 790fd95a397d64c0, `idle_look` cd9e6814cef99e00, `idle_inspect` 59aefec545719a64 |
| the watchtower's ladder (fetched 2026-10-10, the owner the same day: "have a climb animation for gunners, snipers and rifle squads") | `ladder_climb` (Climbing Ladder: "Climbing Up A Ladder"; looped, its rise left in the root: sha256 `ed76e5b7a74e4894…`) |

| the radio man (fetched 2026-10-14, the owner the same day, yes to "a Mixamo clip of a man kneeling with a handset to his ear") | `radio_talk` (Talking On A Cell Phone: "Male Standing While Talking On A Cell Phone"; 2 to 8 s of its 37 looped, imported left for right, played on the left arm and the head alone: sha256 `729a404fcbb116f4…`). Fetched with it and not used: `radio_grab` (Hiding Grab: "Grabs Radio While Hiding", sha256 `79d0619cfdffb539…`). Nothing in the catalogue kneels with a handset. |
| the medevac's crew and the men thrown off the tower (fetched 2026-10-15, the owner the same day: "yes download the maixamo clips") | `sit_idle` (Sitting Idle: "Sitting In Chair Hands Resting On Thighs"; looped: the pilots in their seats, the crew chief and medic on the sills of its doors: sha256 `2246f5a903c5eba4…`); `fall_idle` (Falling Idle: "Mid-Air Falling Idle"; looped while a man is in the air: sha256 `27a37fbdfb1e6924…`) |
| Rice Fields' river (fetched 2026-10-15, the owner's approval of the Rice Fields plan, which lists them) | `swim` (Swimming To Edge: "Swimming Breastroke To Edge Of Pool"; its stroke, its travel left in the root: sha256 `7d68d7494e11a188…`); `tread_water` (Treading Water: "Floating": sha256 `bf95c032000803cd…`). Not used until the river is built (PLAN, the Rice Fields stages). |
| LZ X-Ray's knoll and the trenches (fetched 2026-11-27, the owner the same day: "add more asset , new climb animations etc (ill open maximo on chrome)") | `crawl_back` (Moving Backward In Crawl Position: "Moving Backward In Crawl Position With Rifle", 0.27 m/s on our man; the prone gait's way back, a man crawling back from where he lay instead of crawling forwards backwards: sha256 `ba709cc4e36fe471…`). Fetched with it and not used (PLAN §12.87). For the knoll: `slope_climb` (Climbing: "Climbing Up A Slope"; on all fours up a slope of about 40° at 0.2 to 0.3 m/s, standing at its start and its end, with no clean loop between: `3e0366a1394a6168…`); `slope_walk` (Walking Up The Stairs: "Male Walk Up The Stairs": `9783bc4830cbd26a…`), `slope_run` (Running Up Stairs: "Running Up Stairs": `c5ba45f92d3f0b2b…`) and `slope_down` (Descending Stairs: "Walking Down A Set Of Stairs": `0cacca0e85a4f695…`): stairs at about 45°, twice the knoll's steepest face, their steps a fifth of a metre, at none of the speeds its men climb at (`simcs gaits`). Mixamo has no walk up a hill; up the knoll a man is his own walk, his feet put on the ground. For the trenches (`SoldierPreview.RenderClimbs`): `vault` (Vault Over Box: "Vault Over Box And Hide": `e3c6dfd4c4e82be6…`), a run at a box waist high, over it and crouched behind it, which nobody in the game does; `box_climb` (Climbing: "Starting To Climb Onto A Box Or Short Fence": `2da682e534d73259…`), which only begins (its hands on the box and a leg swung up) and rises nowhere. |

| turning, stepping aside and coming to a halt (fetched 2026-12-03, the owner the same day, having approved each group by name: "lets add more assets and climbing animations"). **Not yet wired to anything** — they are on disk and measured, nothing in the game plays them. Each was chosen against a number the motion audit already reports, not against a wish: the planted foot sliding **681 cm** over 676 degrees of turning on his heels, **8.1 man-seconds** of crabbing (1.0% of all travelling), and **32.9 man-seconds / 524 cm** of drifting with his legs still. ASSETS.md's own note that the Pro Rifle Pack's "turns, jumps and strafes were left" in October is what left the hole. | **Turns** (Rifle Turn / Rifle Crouch Turn — Mixamo gives eight different motions the same name, so each was verified by measuring it, `SoldierPreview.MeasureClips`): `turn_l90` ("90 Degree Left Turn"; measures 1.30 s, −77°: sha256 `bb4998663337ee17…`), `turn_r90` ("90 Degree Right Turn"; 1.47 s, +85°: `b1b5b20a8f994b0c…`), `turn_l180` ("180 Degree Left Turn"; 1.87 s, −186°: `7512cefa101b9899…`), `turn_r180` ("180 Degree Right Turn"; 1.87 s, +180°: `d390acfb2da62369…`), `crouch_turn_l90` ("90 Degree Left Turn"; 1.23 s, −90°: `1667dc9ad9047cd5…`), `crouch_turn_r90` ("90 Degree Right Turn"; 1.47 s, +84°: `6f8b7f202ecbd621…`). Note they are not true right angles: 77 to 85 degrees for the nominal 90, 186 for a left 180. **Stepping aside**: `side_step_l` (Rifle Side Step: "Rifle Left Side Step"; 1.50 s, 0.35 m left, 0.23 m/s: `8835d8a235cf8dd4…`), `side_step_r` ("Rifle Right Side Step"; 1.17 s, 0.47 m right, 0.40 m/s: `338ae56079cf74f9…`) — the pair is not symmetric. `crouch_strafe_l` (Crouch Walk Strafe Left: "Crouched Rifle Walk Strafe Left"; 1.23 s: `e892f2e3e0f1e706…`) and `crouch_strafe_r` ("Crouched Rifle Walk Strafe Right"; 1.20 s: `71ac471fea921a27…`) are **not a mirrored pair at all** — the left one goes 0.78 m *backwards* while it strafes 1.15 m left, the right one 0.84 m *forwards* while it strafes 0.96 m right. Used as a left/right pair they would disagree. **Halting**: `walk_to_stop` (Rifle Walk To Stop: "Rifle Walking To Standing"; 3.57 s, 1.65 m forward: `682e3ef63e1761d7…`), `run_to_stop` (Rifle Run To Stop: "Rifle Running To Standing"; 1.47 s, 2.63 m: `6d2e94bf16fb5c7c…`). **Cover**, fetched with no measured number behind it and carrying §12.89's risk that a clip authored for a flat wall reads wrong on sandbags: `take_cover` (Taking Cover: "Taking Cover Against A Wall With Rifle"; 2.27 s, turns −174° — he puts his back to the wall: `cdbb2e0934c96915…`), `cover_idle` (Taking Cover Idle: "Cover Idle Against A Wall With Rifle"; 2.27 s, still: `3a7ed092ca60fb5b…`). |

| coming round on his belly, and a second look for a standing strafe (fetched 2026-12-03 on the owner's "yes and yes" to a standing strafe at walking pace and a prone turn in place, after §12.97 found the first fourteen did not fit). **`prone_turn_l` and `prone_turn_r` are wired**; the four strafes are not. | **The shuffle round, wired**: `prone_turn_l` (Prone Left Turn: "Turning Left While Prone"; 1.03 s, −41°, 39 deg/s: sha256 `c10216a824622110…`), `prone_turn_r` ("Turning Right While Prone"; 1.30 s, +44°, 34 deg/s: `e135c69a05ef71d4…`). Unlike every other clip here these keep their root **rotation** (`lockRootRotation = false`), because ArmyView still owns which way a man faces and a baked turn would turn him twice over. Note the trap: Mixamo also lists a "**Game Blend**" variant of each, and both of those measure **0° of turn and 0.00 m of travel** — they are blend-target poses, not turns. They were fetched first, measured, and discarded (`d451f419…`, `3a7ed092…` are not on disk). **The strafes, not wired**: `side_walk_l` (Strafe Left: "Rifle Walk Strafe Left"; 1.03 s: `581f1a8bb729f19b…`), `side_walk_r` ("Rifle Walk Strafe Right"; 1.43 s: `e6d08362d64d9f5a…`), `side_aim_l` (Strafe: "Strafe Left While Aiming Rifle"; 0.53 s: `4f8c0038df28c96d…`), `side_aim_r` ("Strafe Right With Rifle"; 0.67 s: `1346d236c80c0ac9…`). All four are faster than `side_step` and all four are **diagonals, not side steps** — 61%, 54%, 62% and 46% of their travel is sideways, against 100% for `side_step_l/r`. They move about 38° off a man's front, and the view needs 72° to 107°. The catalogue has no standing rifle strafe that is both quick and square (§12.98). |

### Weapons — `Assets/_Project/Art/Weapons/`

**The radio man's set: sourced, with its antenna and handset built** (added
2026-10-14, on the owner's word the same day). "PRC-77 Military radio" by
hurraciodurrski (Petr Švenda), Sketchfab, **CC BY 4.0**,
`https://sketchfab.com/3d-models/6a922dac23c14d8eba768d06c36e7aa6`, 16,208
triangles, the GLB with 1024 textures (sha256
`cd66138ce60707ad9628c1d765d4dc509b64eeafceccd6bfc0a93f0fd9542a31`, in
`SourceArt/sketchfab/radio/`, git-ignored); credited in the game's settings.
The PRC-77 is the PRC-25 of 1965 made over in 1968: the same box to look at.
What was changed, as the licence asks to be said: stood as it is worn, scaled
from the file's half-centimetres to the set's 25 x 28.5 x 10.5 cm, the dial's
glass left out, its colour re-baked with the shade of its own hollows onto a
512 atlas; and a metre of tape antenna on its mount and an H-189 handset built
here (the file has neither) by `tools/blender/radio_import.py`.

| file | sha256 |
|---|---|
| `radio.fbx` | `bfa31c8271770f665540ccab241d0b7a3a4f8d79cce223816776ed2c95648504` |
| `radio_albedo.png` | `ffc2568f589f1f8a185daa82c5853531d8a1e22e9f3dc83c33a8260f157db610` |

**Built, not sourced** (`tools/blender/weapons.py`; nothing downloaded, so
nothing to license). Every class had carried the earlier build's one rifle, a
box with a rod on it. Twelve weapons now, each from its side profile at its
published length, parts extruded and chamfered, barrels turned:

| model | weapon | length m | who carries it |
|---|---|---|---|
| `m16` | M16A1 | 0.986 | US riflemen |
| `m60` | M60 | 1.105 | the M60 team and the weapons squad |
| `m79` | M79 | 0.731 | the weapons squad's grenadier |
| `m3` | M3A1 "grease gun" | 0.757 | engineers |
| `m40` | M40 with its scope | 1.117 | the US sniper |
| `mortar` | M19 60 mm tube | 0.819 | the mortar team |
| `ak` | AK-47 | 0.880 | NVA |
| `sks` | SKS | 1.020 | guerrillas |
| `rpd` | RPD | 1.037 | the NVA squad's gunner |
| `ppsh` | PPSh-41 | 0.843 | sappers, a cell's point man |
| `mosin` | Mosin-Nagant 91/30 PU | 1.232 | the VC sniper |
| `rpg` | RPG-7 with a PG-7 round | 1.340 | the RPG team |

One 8 x 1 palette (steel, black plastic, two woods, olive paint, glass, brass,
canvas), read point-filtered; 172 to 476 triangles a weapon. Each mesh carries
empties for its butt, muzzle, up and the two wrists, which is where Unity gets
the grip from. `captures/weapons.png` shows them side on.

| file | sha256 |
|---|---|
| `weapons.fbx` | `6c7e91484cda7be2d107509b5164d341b638ab0934354e6d3ba1de34477e0f91` |
| `weapons_palette.png` | `8211ab0b7173fcc264b8f80a57b535d9eab0eeaecb60365d44508ad6102732c3` |

**The weapons, sourced** (PLAN §12.44), 2026-10-13. The owner, of the weapons built here: "those guns
don't look detailed enough. We want almost replicas, source them online". Eleven models from Sketchfab, each
**CC BY 4.0** (checked on each model's page through Sketchfab's API the day it was fetched: licence `by`,
downloadable), fetched with the owner's sign-in as the 1024 or 2048 GLB into `SourceArt/sketchfab/` (git-ignored).
`tools/blender/weapons_import.py` keeps the weapon alone, turns it to this game's frame, scales it to its real
length, thins it, and bakes its colour onto one atlas. The authors are credited in the game's settings, as the
licence asks; the derived meshes and atlas are in the repository, which CC BY allows with that credit.

| weapon | model and author | page | triangles | length m | sha256 of the download |
|---|---|---|---|---|---|
| `m16` | "M16A1" by SeveN-Models | `https://sketchfab.com/3d-models/a27a642fea8c465a910ee5b6df0efd85` | 24618 → 5000 | 0.986 | `bae5de95f4b3fb3c5488fdad88e4eb83011ff2249a0cce089af493d1807fb01f` |
| `ak` | "AK-47 - Game Ready Assault Rifle Weapon" by billyjackman3d | `https://sketchfab.com/3d-models/dc58144409534abbb60970638d171f9f` | 9152 → 5000 | 0.88 | `f682bf46b0b00a69658c2c1fba1d4a17e61c180778b4da79e7ef9c241a27990f` |
| `sks` | "Type 56 Carbine / SKS" by haoliu95 | `https://sketchfab.com/3d-models/d5fc1eb5bbd549b7818a63f4decaa86f` | 26458 → 5000 | 1.02 | `9cdd9fa48777e82e435177718c5517fc35aa569d6652b6c9edc9f6ecabc50953` |
| `m60` | "M60 Machine Gun" by studiolab.dev | `https://sketchfab.com/3d-models/b0bcc1b6363744d096b1b51c619d79d5` | 113594 → 7000 | 1.105 | `ee9ce944c1e85526902cb7f5af275af6fb9430f2f3e74060ce4880fd5d9a77fc` |
| `rpd` | "RPD Hand Machinegun" by Polly_Hermiston | `https://sketchfab.com/3d-models/6e6b6f55c3544bb6a817b51b82a42a76` | 35656 → 6500 | 1.037 | `0001342d7e7395cf2f19b1e53abc7a18699d3cb5339bbd6868652a74c0a1f0a1` |
| `ppsh` | "PPSh-41" by Artem.Goyko | `https://sketchfab.com/3d-models/089bdfb09ada407da3e75cfcbe2180fe` | 13503 → 5000 | 0.843 | `31e19f3cdd5b56740d87f81d7c47e4e4ed0b99885d68ca0df443d70f396dd966` |
| `m3` | "M3 ("Grease gun")" by XxRxX | `https://sketchfab.com/3d-models/3d30b825985647ef80662b84a498449c` | 19183 → 4999 | 0.757 | `57bca349af1dec14eca945f1a4fb67bdc3fd832a1f6996ebf64cfa38c1e8344c` |
| `m40` | "Hunting Rifle" by Tnkii | `https://sketchfab.com/3d-models/5df7cc598b134b1cb19d41669df05c4b` | 14860 → 4999 | 1.117 | `98a0077d9c7cdb6ce0a2d225de732cf6408f11a77d156092951f40936b9b15dd` |
| `mosin` | "Mosin Nagant M91 30 PU sniper" by Kazches | `https://sketchfab.com/3d-models/47e79809ba174f1c8d15954b38102309` | 17718 → 4999 | 1.232 | `f1c6b0a03ab2a7af5f73489940de712de1109db9045ba5cb66403926eafe3ec4` |
| `m79` | "M79 Grenade Launcher" by denis1.eremin | `https://sketchfab.com/3d-models/f1309916894a45e3ae6eb24f17f728d4` | 8451 → 5000 | 0.731 | `ba1e02d806002aba0f71c539cf2ef57a0bf1f50d7a7f05be6c844d38842f1180` |
| `rpg` | "RPG 7 ( Free Model )" by javadbayat | `https://sketchfab.com/3d-models/99c0af8a1803490a86edc48cd3bfc700` | 10294 → 5000 | 0.95 | `0f007c55ba2764767cb53daf134ca2a0528c94b1958e08bcec2512759aab9b2e` |

What was changed, as the licence asks to be said: each was reoriented, scaled, reduced in triangles and re-baked
to a shared atlas; the M16's second rifle, the SKS's loose cartridges, the M60's bullet and the RPG's rocket were
left out. The "Hunting Rifle" stands for the Marines' M40 (a Remington 700 with a scope; no free M40 was found).
The SKS carries a small decal on its stock as its author made it. The mortar's tube is still the one built here.

| file | sha256 |
|---|---|
| `guns.fbx` | `7f015db2b894cf8dd0b7772a37d6098f241bef82b6f08ed02fb3586ba077a00b` |
| `guns_albedo.png` | `6ef9baa32f612f2bfddb5452712355d3047b008cca20cc97afe1b01a6266fb22` |

### Aircraft, sourced — `Assets/_Project/Art/Structures/aircraft.*`

What a call-in brings (PLAN §12.45; the owner, 2026-10-13: "Source the jet and Huey for stage 4"). Two models
from Sketchfab, each **CC BY 4.0** (licence `by`, downloadable, checked through Sketchfab's API the day each was
fetched), fetched with the owner's sign-in into `SourceArt/sketchfab/` (git-ignored) and made into
`aircraft.fbx` and `aircraft_albedo.png` by `tools/blender/aircraft_import.py`. Credited in the game's settings.

| name | model, author | address | triangles | sha256 of the GLB |
|---|---|---|---|---|
| `jet` | "F100" by manilov.ap | `https://sketchfab.com/3d-models/a9ea47d5af0f4833a50f76350bd99417` | 8819 | `4e7fd47cdabb2b10b954fdc2c75df1b0754699a6c998b38c530195d40d806f63` |
| `huey` | "UH-1 B with (half modeled cockpit)" by TonyWony | `https://sketchfab.com/3d-models/08d48d13e6ac46a6a2d3fcd68db41799` | 12314 + rotor 748 | `4049f932d527ade9fd9b8541f12272042398c6f51a754e8d4bc8181f035d63bd` |

What was changed, as the licence asks to be said: each was joined into one mesh, turned (the UH-1B's file has it
on its side), scaled to the real aircraft (the F-100 15.2 m long; the UH-1B's airframe 12.7 m, which gives its
main rotor 13.4 m across, as the real one), its colours re-baked with the shade of its own hollows onto one
atlas, its canopy glass baked dark, and the UH-1B's main rotor cut off as a mesh of its own so the game can turn
it. The F-100 wears South-East Asia camouflage and the UH-1B US Army markings, as their authors made them.

| file | sha256 |
|---|---|
| `aircraft.fbx` | `1206d08792f870d1397be8f0c90513b5b6224bf7ef77235fec4bba12c3aa196f` |
| `aircraft_albedo.png` | `75084c0165d3de0df2954d0e2b0c89d828e80597a76283b9e23b2ac4732b2146` |

### Structures — `Assets/_Project/Art/Structures/`

**Sandbag walls, built as geometry** by `tools/blender/sandbag_mesh.py`
(nothing scanned exists). Three playtests reported them as "too clean",
"too new" and flickering. As baked cards, two overlapping at one depth fought
for the pixel; as bags they cannot.

- **Bags:** each its own size, lumps and droop, tied at one end, laid in
  running bond and settled into the course below. Four 2.4 m runs: `tall_a`,
  `tall_b` (7 courses, 1.15 m, 4,608 triangles) and `low_a`, `low_b`
  (3 courses, 0.49 m, 2,016 triangles).
- **Cloth:** Poly Haven **hessian_230** (burlap), **CC0**, fetched 2026-10-01
  as 2K JPG from `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/2k/hessian_230/`
  (`_diff`, `_nor_gl`). Only its unevenness is used, as a tiling detail map:
  the threads themselves are under two pixels at the closest zoom and beat
  against the pixel grid, so the 40-400 texel band of the scan is kept and
  the weave is not.
- **Colour:** per bag, jute gone khaki (62%) or olive drab gone grey-green,
  each lighter or darker by its own amount.
- **Weather, baked from the wall itself:** earth in every crease (occlusion),
  tops sun-bleached and dusty, the foot damp and greening, stains, and each
  bag's own folds and side seams as a normal map.

One 2048 atlas, a cell a bag (10 x 10), with the unwrap favouring the sides a
wall shows. The game lays the runs end to end along every sandbag wall, the
bunker, the trench parapets and the firebase revetments, tilted to the ground
under them; the firebase's east wall now runs away from the lens instead of
being drawn face-on.

| file | sha256 |
|---|---|
| `hessian_230_diff_2k.jpg` (source) | `1c1d66e3764dded1cfafa5147ea56a28ef7648e3c5cae6892b8dada92d408685` |
| `hessian_230_nor_gl_2k.jpg` (source, unused since the weave was dropped) | `a285b3716eed4e7c8eddbe9412d35049c2e05e85d9dc78d6052ab74db5041204` |
| `sandbags.fbx` | `88d5e7d8cbf954ded3f0b00cd425122f52f08d8446428eadd72681ad6f3f526e` |
| `sandbags_albedo.png` | `b8038223966d34c2597513d195feef0a33f381bc9cd26ff22d7f1b0082e58a6f` |
| `sandbags_normal.png` | `4b42a737cc1e88798a4592e0545af53cd5f4fe057d98809c716962f18e9cc08c` |
| `sandbags_mask.png` | `4702d50d41d1cbdee27886312823245998785c41658b48762be227d1b2f5bd23` |
| `sandbags_weave.png` | `97bcefae516f9f9d05abe10043024aca156b90ad248a0261c56634cda2c23c93` |

**The firebase's vehicles, tower and bunker timbers, built as geometry** by
`tools/blender/firebase_mesh.py` (PLAN §12.43), 2026-10-12: two M35 trucks,
an M151 jeep, the watchtower in six members, a bunker's posts, beam and roof
logs. Nothing was downloaded for them. Paint, canvas, rubber and glass are
made in the script; the timber is Poly Haven `weathered_planks` and the roof
`corrugated_iron_02` (both CC0, already here for the cards these replace).
The cards themselves (`Art/Props/firebase*`) are removed.

| file | sha256 |
|---|---|
| `firebase.fbx` | `ab14b5bef6df67c446a1298ef6928cd420b4669f1398bdf05616331197e09d38` |
| `firebase.json` | `67085266969441e9e24abf2d5f4e662f73a3102f0b3d6f8f4aae6a90024f05f8` |
| `timber_albedo.png` | `ad0241b0a043690f76adeba39ce6109e21aec0194ce73412fed870a5a9889b16` |
| `timber_mask.png` | `9d4c8eb6dc803ff97fe86a6a1503f5cacc1f397e97780c45e36b1c56bdb80987` |
| `timber_normal.png` | `c680a1f67a585492c91b6dfff33fdcfe20623585ff6c2873dc39f016388e2401` |
| `vehicles_albedo.png` | `0d715654c8cccfe842a78dd97934708a35a7093d52dc2188e57e4924379a8fcd` |
| `vehicles_mask.png` | `fc79a0c82559aa7370397a0436e7ba61e94722ca48cd45f672340586f35c646a` |
| `vehicles_normal.png` | `ff87722fc4711b8fba5b40503653590b7613410f9c2549c2870882db6a584f2f` |

### Props — `Assets/_Project/Art/Props/`

**Sandbag walls** moved out of this folder on 2026-10-01: they are meshes now,
under *Structures* below. The cards baked here from ambientCG Fabric066 and
Fabric044 are gone; the firebase's tower and trucks still use Fabric066
(ambientCG, **CC0**, fetched 2026-09-30 as 2K PNG; `Fabric066_2K-PNG.zip`
sha256 `40782dab549e9d67a7681a65eaebbc1fb4a8e82972a490722da23daec86eb08f`).

**The firebase's structures, built.** They are baked as one atlas,
`firebase_*.png`, with four props. Each texture is laid in metres, so it sits
at true scale.
- **Watchtower:** 10.3 m. Splayed timber legs with X-braces in three bays, a
  plank deck, a sandbagged cabin, corner posts, a tilted corrugated roof, and
  a ladder up the front.
- **M35 2½-ton trucks:** 6×6 with dual rear wheels. One has its OD canvas
  cover on, the other has its bows bare and ammunition crates in the bed.
- **M151 jeep:** open, with an antenna and a spare.

Paint is olive drab at albedo 0.075, tyres 0.025.

The textures are **CC0**, fetched 2026-09-30 as 2K PNG:
- timber: Poly Haven **weathered_planks** (Dario Barresi, Dimitrios Savva;
  2 m scan);
- roof: Poly Haven **corrugated_iron_02** (Jenelle van Heerden, Sergej
  Majboroda; 2.7 m);
- truck canvas and seats: Fabric066, as above.

| file | sha256 |
|---|---|
| `weathered_planks` diff + nor_gl (source, concatenated) | `4e35fe6190d7fc5b2edb433efae9a166a4aa1a9bfa1effa7a1d6832ec7f9adba` |
| `corrugated_iron_02` diff + nor_gl (source, concatenated) | `9770915fab95fa365cff42e0bf1132cba8b39ea3e6f37bea3bf8b4b750451128` |
| `firebase_albedo.png` | `c7d2cb305022ab626e48a52d16cfc91efa9cb3873089f975a14b1542dffddeea` |
| `firebase_normal.png` | `2c6056ba53c6d7dcfb74fcc59a109653470b2b454076a431a8aaa2c01968dd62` |

| file | source | URL | licence | sha256 | fetched |
|---|---|---|---|---|---|

### Effects — `Assets/_Project/Art/FX/`

**The fighting's fire and smoke**, packed by `tools/art/fx_atlas.py` (PLAN
§12.42) from **Unity Labs' "VFX image sequences and flipbooks"**: sheets of
frames of simulated explosions, smoke and fire that Unity released **CC0**
(its post of 28 November 2016: "Today, we release some of these sequences
under CC0 license so you can use them in your projects.",
`https://unity.com/blog/engine-platform/free-vfx-image-sequences-flipbooks`,
read 2026-10-12). Fetched 2026-10-12 from
`https://unity3d.com/files/labs/downloads/vfx/assets01/<name>/<name>-flipbooks.zip`
into `SourceArt/unitylabs/` (git-ignored); each archive holds the sheet as
`.tga` and `.exr`, and the `.tga` is what is used.

Until now every flash was a star and every puff a blob of noise, both computed
in the shader. The owner, 2026-10-12: "the actual shots being fired need some
work".

| sheet | frames | what it is here |
|---|---|---|
| `Explosion01-light-nofire_5x5` | 25 | a burst of smoke with no fire in it: dirt kicked up by a round, a grenade's dust, the earth a shell throws, a shell's smoke, a smoke screen |
| `Explosion00_5x5` | 25 | a ball of fire going to black smoke: the fire in a shell's burst, over the scene, and its light added on top |
| `WispySmoke01_8x8` | 64, looping | smoke that hangs: gun smoke, a rocket's trail, a grenade's smoke |
| `CandleSmoke01_20x4` | 80, looping | a thin thread of smoke: in the atlas, not drawn yet |
| `FireBall01_8x8` | every other of 64, looping | a ball of flame: the flash of a shell, a grenade and a launcher, a rocket's motor |

Three things in the atlases are made by the script, not copied:

- **Muzzle flashes.** Eight tongues of gas seen from the side and eight stars
  seen down the barrel or through a flash hider's slots (three to six spikes;
  the M16 of 1965 had three prongs). Their shape is drawn, soft, by how hot
  the gas is, and their broken edges come from frames of `FireBall01`.
- **Specks:** four clods of earth and four drops.
- **A spent case**, side on and a little end on.

And three things are done to the sheets: the smoke is stored as colour times
alpha (a clear texel then has no colour of its own to leak into the filtering
round a puff's edge); the grey sheets keep their light and shade but are
stretched to one level, so one tint gives one colour on any of them; and each
frame of a five-by-five sheet (204.8 px) is resampled to 200 px in a 204 px
cell, so no frame's edge is its neighbour's.

Fetched and looked at, not used: `Explosion02HD_5x5` (a hotter, larger ball of
fire: for the air strike, Stage 4), `WispySmoke03_8x8`, `FireBall03_8x8`.

| file | sha256 |
|---|---|
| `CandleSmoke01-flipbooks.zip` (source) | `c93ac8f83e24c91d23e748fc09ab80373596a555c79b5511d9c7646db3cb3aec` |
| `Explosion00-flipbooks.zip` (source) | `5931820e3e8f5062446b059bf4b0489a8fc56df5de35170721fe9cd4139d6d42` |
| `Explosion01-light-nofire-flipbooks.zip` (source) | `04007bd02ee96b86eb898a08b99ae0bc70b225e5737060b6d68552cd340ddee6` |
| `Explosion02HD-flipbooks.zip` (source, unused) | `e50413b9b7adaf2b85ee81c25fcf8e6ee9365e9912f2fa6b35875e25d5ddf3e6` |
| `FireBall01-flipbooks.zip` (source) | `f60de3f2ce56f941d6f089ea4ea93e3ae51c63fac84c1aa0d6615022f8647010` |
| `FireBall03-flipbooks.zip` (source, unused) | `2128c99e763974c83a64d590389398b078aecd5a088287409644fa4a65f3f3c3` |
| `WispySmoke01-flipbooks.zip` (source) | `f9bdc88948ff18a7d3e6332b68f2f2ff17e9a64c6feb821e05388f4f23dbcff0` |
| `WispySmoke03-flipbooks.zip` (source, unused) | `489e3158a5c082fa87d5f768bb4bd3065b595c0a0768ba63706d46cce883c69b` |
| `fx_smoke.png` (2048 x 2048) | `8923db0ae04ee8cb1d88b7a5c41bb71076d444b838239a755a39a32531384d14` |
| `fx_glow.png` (2048 x 1024) | `ca6ccc2250d49843cd78cf819f6681c758ab6fba50def1e451bdd7d52454490b` |

## Approved sources

Checked for licence terms, not just for a CC0 badge.

| source | what for | licence | notes |
|---|---|---|---|
| Poly Haven | HDRIs, ground and bark textures, props | CC0 | Resolution tiers size the *textures*, not the mesh — check the geometry |
| Unity Labs VFX flipbooks | Fire, smoke and explosion sprite sheets | CC0 | Unity's own blog post states the licence; the 2016 download links still answer |
| ambientCG | PBR materials: earth, sandbag, canvas, metal | CC0 | |
| Mixamo (Adobe) | Humanoid animation and rigging | Adobe royalty-free: use in games, no redistribution of the raw files | Needs the owner's Adobe ID |
| Adobe Photoshop 2026 | Authored textures, atlases, portraits | our own work | Installed, scriptable |
| Quaternius | Low-poly vegetation, props, vehicles | CC0 | Stylised; mixing with scans reads as two games |
| Kenney | UI, prototyping | CC0 | |
| Freesound | Ambience, weapon layers | **CC0 filter required** | Site hosts CC-BY and CC-BY-NC too |
| OpenGameArt | Gap-filling | **CC0 filter required** | Same caveat |

## Rules, learned the hard way

1. **Look at a texture before using it.** The previous build's first pick was
   blue dotted shirting for fatigues and patterned red upholstery leather for
   boots, both chosen by asset ID without opening them.
2. **Check the geometry, not the label.** A Poly Haven `tree_small_02` at "1k"
   had a 90.7 MB `.bin`. Nothing else in that set exceeded 1.7 MB.
3. **Reject on style as well as licence.** Correctly licensed and wrong for
   the project is still wrong.
4. **One visual family: photoreal** (owner, 2026-09-29). Stylised packs are out
   wherever they would stand next to scanned material.

## Explicitly rejected

Carried forward from the three.js build so they are not re-evaluated.

| source | licence | why |
|---|---|---|
| CMU Graphics Lab Motion Capture Database | free for all uses, but "you may not resell this data directly, even in converted form" | was rejected as not CC0; now permissible under the 2026-09-29 rule, kept as the fallback if Mixamo is unavailable |
| Bandai Namco Research motion dataset | CC BY-NC-ND | non-commercial, no derivatives |
| Poly Haven `tree_small_02` | CC0 | correctly licensed, 90.7 MB mesh |

## Fonts

The previous build used **Stardos Stencil (OFL 1.1)** — the one approved
exception to CC0, because §7 requires a military stencil face and every
credible one is OFL. The owner approved it on 2026-09-28. If §7's interface is
carried over, that approval carries with it and `OFL.txt` must ship beside the
font.

## Audio

**Sourced, on the owner's instruction (PLAN §12.6).** The previous build
synthesised all its audio. This one uses recordings: dry, close-miked where
possible. The distance is added by the engine, a Web Audio port of the
three.js build's measured graph (`Assets/_Project/Plugins/WebGL/LovAudio.jslib`),
which handles travel delay, air absorption, 1/d spreading and a scattered
tail. The valley's impulse response is generated there; it is processing, not
a sound. `tools/audio/slice_shots.py` builds everything below into
`Assets/StreamingAssets/Audio/` as AAC 44.1 kHz, mono for effects and stereo
for the bed.

**Gunfire: The Free Firearm Sound Library, CC0.** From OpenGameArt,
`https://opengameart.org/content/the-free-firearm-sound-library`; the page
states CC0. Fetched 2026-09-30 as `Prepared SFX Library.7z`, sha256
`cc1ab5a99a0a365105c7c5dd783f4b0b1fe90938114d3ceec53856bfe005f7d6`. The takes
are 96 kHz, 24-bit stereo, several shots each. Single shots are found by
onset, cut with their tail (up to 1.6 s), folded to mono and peak-normalised
to −1 dBFS.

| set | from | shots | used for |
|---|---|---|---|
| `m16_*` | AR-15 (the M16's civilian twin) | 4 | the US rifles |
| `ak_*` | AK-47 | 8 | the VC and NVA |
| `sks_*` | SKS | 4 | the VC and NVA, mixed with the AK so a volley is not one rifle |
| `bolt_*` | Mosin Nagant | 4 | the VC marksman (2026-10-01: both sides' snipers; the American one has his own since 2026-10-02) |
| `sniper_*` | Tikka (a bolt action in .308) | 4 | the US sniper: as near the Marines' M40, a Remington 700 in 7.62 NATO, as the library has (added 2026-10-02; the owner, playtest 6: "sounds for sniper") |
| `m3_*` | 1911 (.45 ACP) | 2 | the US submachine gun, the M3 grease gun, which fires the same cartridge (added 2026-11-30, PLAN §12.88). It played the VC's PPSh a fifth lower until then. Measured over the 120 ms after the report, the 1911's spectral centroid is 4247 Hz against the PPSh's 5235 and the library's one submachine gun, the Carl Gustav M45, at 5278: the cartridge is what makes an M3 sound like one, not the action, so the pistol in .45 is nearer than the 9 mm sub-gun. The game spaces single rounds at each weapon's own rate, so the M3's slow chug comes from that and not from stretching a recording |

These are CC0, so they are committed.

**Explosions, cracks and the jungle: Sonniss #GameAudioGDC 2017.** The terms
are in the bundle's licence (read 2026-09-30): worldwide, royalty-free,
personal and commercial use, no attribution required. Sounds may be
distributed as part of a production, but **may not be sold as-is**. Fetched
from the official mirror `ftpmirror.your.org/pub/misc/sonniss2017/individual/`
by `tools/audio/fetch_sonniss.sh`, which checks these hashes. Per the owner's
public-repo rule, the processed files live in the **git-ignored**
`Assets/StreamingAssets/Audio/licensed/` (their `.meta` files are committed)
and are rebuilt from `SourceArt/`.

| set | source file (pack, supplier) | sha256 of the source |
|---|---|---|
| `shell_0` | `explosion_large_08.wav` (Explosion Sound Pack, Gamemaster Audio) | `aa26f39d6e9fe6e6942e15fd4260f8da62f201451784995b718b9abfd2af712c` |
| `shell_1` | `explosion_med_long_tail_01.wav` (same) | `fea8024edfe07c5dbb40db53021dcc1c08b88415783bfe27767e3dffd794c08e` |
| `grenade_0` | `explosion_large_no_tail_03.wav` (same) | `7e541b20048559e711d10eb1766e8b4717e6c1feb4529e0adebe0d96fbcaba87` |
| `crack_0` | `bullet_flyby_fast_05.wav` (Bullet Impact Sounds, Gamemaster Audio) | `aaed15696f96ab7e9f6e844eb7b063156720c43abe1fdf88abf3bb50cf0ce7f7` |
| `thump_0` | `bullet_impact_body_thump_02.wav` (same) | `cb84da810687e966e7ed0ae3da269c65b42231bed22dd52696e4619c413e16ab` |
| `ambience_0` | `Jungle quiet insects and birds wide _120407_11.wav` (Thailand sound library, Faunethic / Charlie Atanasyan): a Southeast Asian jungle bed; a 60 s seamless loop from 30 s in, −20 dBFS RMS | `df1da8303fb61f1f8bc371c05a60faf00ab75783f5c3d14126c48244baef8b6e` |

**More of the fighting: Sonniss #GameAudioGDC 2016, 2017, 2019, 2020**, same
licence (2016 and 2020 read 2026-09-30: identical terms), same mirror
(`.../sonniss<year>/individual/`), same ignored folder; fetched and checked by
`fetch_sonniss.sh`. Takes holding many events are cut where the sound falls
quiet (`slice_shots.py` `events`).

| set | source (year, pack) | sha256 of the source | used for |
|---|---|---|---|
| `mg_0`, `mg_1` | `M1919A4_..._5m_behind_ORTF_...Triple_shots_x_1.wav`, `..._200m_left_behind_...` (2016, Pole Position: M1919A4 Browning .30 cal) | `35e04fb9…`, `01ecc109…` | one US man in five fires bursts |
| `mg_2` … `mg_5` | `warfare_t2_mg_firing_close_projectile_tail_large_field_...wav` (2017, Pole Position: The Warfare Library), 4 bursts | `b7cb77aa…` | the same |
| `smg_0`, `smg_1` | `PPSh41, Firing, t1, Burst, Long, MKH416.wav` (2020, Pole Position: PPSh-41), 2 bursts | `238ad768…` | one VC man in five |
| `mg1_0` … `mg1_5` | the last round of the burst in the M1919A4 take at 5 m, and of the five longest bursts in the `warfare_t2_mg_firing_close...` take: one round each, with the tail it leaves (`slice_shots.py` `last_rounds`), each cut to the same loudness (−16 dB RMS over its first 120 ms) | `35e04fb9…`, `b7cb77aa…` | every round of a machine gun's burst, at the gun's own rate (PLAN §12.42) |
| `smg1_0`, `smg1_1` | the last round of each of the two bursts in the PPSh-41 take, the same way | `238ad768…` | every round of a submachine gun's burst |
| `crack_1` … `crack_10` | `warfare_t3_mg_whizzes_ricochets_bullet_cracks_M10.wav` (2017, Warfare Library), 10 events | `806acf0c…` | rounds passing a pinned man |
| `crack_11` … `crack_16` | `PM_BBI_Bullet_Passby_Whizzby_Airy_5.wav` (2020, PMSFX: Bullet Bys & Impacts), 6 events | `9c697f86…` | the same |
| `thump_1` | `PM_BBI_Bullet_Impact_Hit_Body_Flesh_25.wav` (2020, PMSFX) | `0a7c2e4b…` | a man hit |
| `dirt_0` | `PM_BBI_Bullet_Impact_Dirt_3.wav` (2020, PMSFX) | `ecaa3525…` | misses striking near the listener |
| `bodyfall_0` | `RL_bodyfall_Dirt_M4_Close_Stereo_Hard_Impact_10.wav` (2019, Red Libraries: Bodyfall) | `90d5ae7e…` | a man hitting the ground, a beat after the round |
| `howitzer_0` … `_2` | `Howitzer,M101,C1/C3,105 mm,...` (2019, Airborne Sound: Battlefield Howitzers), 3 reports | `21d5791d…`, `3b5a39a6…`, `86270f9b…` | the battery, far behind the line, once a salvo of a barrage |
| `jet_0`, `jet_1` | `Jet,Fighter,CF-18,Hornet,By,...`, `Jet,Fighter,F-16,...,By,...` (2019, Airborne Sound: Jet Fighter Maneuvers) | `588f6a27…`, `6bce891e…` | the air strike's pass (modern jets standing in for the F-100 and A-4) |
| `radio_0` | `Military Radio Voice A (HHG) Troops In Contact Message.wav` (2019, Apple Hill Studios: Military Radio Voices), whole | `daac19ce…` | first contact, for a US player |
| `call_0` | `Military Radio Voice D (HI-3) Forty Mike Mike Request.wav` (2019, Apple Hill Studios), whole | `512034ba…` | a US player's call-in going out (it asks for 40 mm; it is the voice and the net that are wanted) |
| `rotor_0` | `Helicopter,Bell,222,Idle,Grow,Take Off,Away - faint background birds.wav` (2019, Airborne Sound: Vehicles Aviation), 74 to 94 s | `71eda572…` | the medevac coming in, setting down and going: a two-bladed Bell 222 standing in for the UH-1 (no Huey is in the bundles, and the one free recording found, on Wikimedia Commons, is CC BY-SA) |
| `incoming_0`, `incoming_1` | `PM_BBI_Bullet_Passby_Whizzby_Airy_5.wav` (2020, PMSFX), events 0 and 2, played at 0.5 and 0.45 of their speed and cut to stop as they are loudest | `9c697f86…` | **a stand-in** for the rush of a shell coming in, ending as the guns' rounds burst (nothing free or licensed was found with a shell coming in) |
| `timber_creak_0` | `Bluezone_BC0254_wood_creaking_tree_005.wav` (2019, BlueZone: Wood Sound Effects), 1.2 to 3.3 s | `ba14d88d…` | the watchtower's legs groaning as they give (added 2026-10-15; the owner: "that sound needs to be changed") |
| `timber_snap_0` | `Destruction_Wooden_2.wav` (2019, InspectorJ: Wooden Fence Destruction) | `2b68b6e3…` | its legs breaking |
| `timber_crush_0` | `Bluezone_BC0254_wood_crushing_branches_001_001.wav` (2019, BlueZone: Wood Sound Effects) | `a789fe63…` | its bracing tearing off as it goes over |
| `timber_thud_0` | `Bluezone_BC0254_wood_falling_log_002_006.wav` (2019, BlueZone: Wood Sound Effects), played at half speed | `312d5dc9…` | the weight of it striking the ground |
| `timber_pile_0` | `Dropping_WoodPile_79.wav` (2019, InspectorJ: Wooden Fence Destruction) | `2c3bd81e…` | its timbers coming down on each other |
| `timber_knock_0` | `Impacts Hard - Short Wobbly Tail 01.wav` (2017, Double Trouble Audio: Wood Impacts and Debris) | `5213783d…` | a timber striking after |
| `timber_rustle_0` | `Rustles - Pile, Debris 22.wav` (2017, Double Trouble Audio: Wood Impacts and Debris) | `a94061d2…` | the wreck settling |

**Rice Fields' water: Sonniss #GameAudioGDC 2017 and 2018** (added 2026-10-17, under the approved Rice Fields plan's
yes for "a river/stream ambience, splashes, swimming"). The 2018 bundle's licence (`SourceArt/audio/sonniss2018/License.pdf`,
read 2026-10-17) has the same terms as the other years'. Same mirror, same ignored folder, fetched and checked by
`fetch_sonniss.sh`, cut by `slice_shots.py`.

| set | source (year, pack) | sha256 of the source | used for |
|---|---|---|---|
| `plunge_0` … `_3` | `W 04 Water_24_Splashing, Sailing, Small, Fishing, Ship_T03.wav` (2017, West Wolf: WATER), 1.35 s round each of the take's four strongest splashes (at 1.84, 11.25, 89.49 and 107.77 s, found by their loudness over 50 ms, 10 dB over the take's lapping) | `aec32c1c…` | a man going into the river, a body falling into it, the bridge's halves striking it (lower and slower), what a burst in the water throws up coming down |
| `splash_0` | `fish_small_jump_04.wav` (2018, Soundrangers: Hydrology Bubbles and Splashes) | `cbbcbf5c…` | a man wading through the river, a push at a time; played higher, a round into the water |
| `mud_0` | `mud_splat_heavy_03.wav` (2018, Soundrangers: Hydrology Bubbles and Splashes) | `79ada977…` | a man climbing out onto the bank; a body into a paddy's hand of water |
| `river_0` | `stream_08_60_loop.wav` (2018, Soundrangers: Hydrology Streams, Rivers And Lakes), whole: a 61 s loop, −22 dBFS RMS | `a4e1d89a…` | the river's bed, under everything, louder as the lens comes to the river |

**The air strike's bombs and napalm: Sonniss #GameAudioGDC 2018 and 2020** (added 2026-10-17, under the approved plan's
yes for "napalm / fire whoosh and burning, large bomb explosions"; MatchOptions.Strike, PLAN §12.61). Same mirror, same
ignored folder, fetched and checked by `fetch_sonniss.sh`, cut by `slice_shots.py`. Loudness of each cut (its loudest
300 ms, decoded): the bombs -6.5 to -10 dB, a shell -6 (they are played as loud, the bombs with longer bodies); the fire
-22, the smoulder -33 (played up to be heard over the field).

| set | source (year, pack) | sha256 of the source | used for |
|---|---|---|---|
| `bomb_0` | `BigExplosion02.wav` (2020, Stefano Cremona: Explosions), its first 8 s | `25ebf2f4…` | a 500 lb bomb, with its long rumble |
| `bomb_1` | `DeepExplosion02.wav` (2020, Stefano Cremona: Explosions), 4 s | `871cd928…` | the same, deep |
| `bomb_2` | `Bluezone_BC0271_explosion_outdoors_large_005.wav` (2020, Bluezone: Tank - Explosion Sound Effects) | `d7950df1…` | the same, sharper |
| `debris_0` | `Bluezone_BC0271_debris_falling_rock_dust_002.wav` (2020, the same) | `3ce20c63…` | the earth a bomb threw up coming down after it |
| `napalm_0` | `Designed Fire - Impacts - Large, ignition 03.wav` (2018, Gregor Quendel: Designed Fire), 0 to 4.5 s | `1d0632a6…` | the napalm catching all along its line |
| `napalm_run_0` | `Designed Fire - Swooshes - Burst, evolving 34.wav` (2018, the same), 1.5 to 8 s | `0517904d…` | its canisters bursting along the line as the jet goes over |
| `fire_0` | `Burning_House_t2_Fire_high_intensity_with_sizzling_and_some_debris_RE50_1.wav` (2018, Pole Position: The Burning House Library), 20 to 32 s | `afa7a6c9…` | the napalm burning |
| `embers_0` | `Burning_House_t4_Fire_low_intensity_with_crackling_MKH8060.wav` (2018, the same), 10 to 30 s | `69b70331…` | the fire burned down, crackling |

Fetched but not used yet: `lake_waves_lapping_gentle_02_60_loop.wav` (2018, Soundrangers; `d5905007…`), for the paddies'
water if it is wanted; `warfare_t1b_cannon_firing_forest_distant_...wav`
(2017) and
`Asia_Echoes_Tam Coc_Forest_Day.wav` (2020, Spectravelers: Asia Echoes, Laos -
Vietnam; a Vietnamese forest for the bed, to be listened to before use).

**The launchers and the mortar: US government footage, public domain**
(added 2026-10-09, on the owner's word; until then the battery's howitzer,
pitched up, stood in for all three). Neither the Sonniss mirror nor the
firearm library has a launcher or a mortar. These are the soundtracks of
three videos on Wikimedia Commons, each marked there as public domain because
it is a work of the US armed forces. Fetched and hashed by
`tools/audio/fetch_free.sh`; the reports were chosen by looking at each
soundtrack's spectrogram for ones with no voice or music over them, and cut by
`slice_shots.py` (`PUBLIC`) at the times given. They are free to pass on, so
the cut files are committed.

| set | source on Commons (credit) | sha256 of the video | cut, s |
|---|---|---|---|
| `m79_0`, `m79_1` | `File:M203 Grenade Launcher IFS.ogv` (Office of Naval Research; an M203 firing the M79's own 40 mm round) | `04f4d7f1…` | 29.58 to 30.15, 32.25 to 32.90 |
| `rpg_0`, `rpg_1` | `File:U.S. Paratroopers Fire Polish RPGs.ogv` (DVIDS 355172, Lloyd Harger; RPG-7s) | `87f47300…` | 29.32 to 31.40, 32.37 to 33.15 |
| `mortar_0`, `mortar_1` | `File:KW26 Mortar LFX, Baturaja Combat Training Center, Indonesia 2026 (NO GRAPHIC) (1022331).webm` (US Marine Corps, Lance Cpl. Andrew Knight; an 81 mm mortar) | `0e19a534…` | 26.90 to 27.75, 33.70 to 34.65 |

They were picked by eye and have not been listened to by anyone: the owner's
ear is the check.

**Music: Kevin MacLeod, Creative Commons Attribution 4.0** (added 2026-10-09;
the owner's decision of 2026-09-30 was "a free licensed score, logged with its
attribution"). Two pieces from `incompetech.com/music/royalty-free/`, whose
FAQ gives the licence and the form of the credit. Chosen from the catalogue's
own descriptions (dark, suspenseful; percussion and strings; flute and
percussion) and for a level that stays even under gunfire (`Crypto` varies
3 dB from its quietest tenth to its loudest twentieth, `Drums of the Deep`
10 dB). Re-encoded whole to AAC 96 kbit/s stereo; streamed, not decoded,
behind the MUS button, one piece a match.

| file | piece | ISRC | sha256 of the source MP3 |
|---|---|---|---|
| `music_0.m4a` | Drums of the Deep (2:54) | USUAN1400021 | `da4aa574…` |
| `music_1.m4a` | Crypto (3:24) | USUAN1600013 | `f09ba8bf…` |

The credit, which the licence requires and the game shows in its settings
(`Screens.MusicCredit`):

> "Drums of the Deep" and "Crypto", Kevin MacLeod (incompetech.com).
> Licensed under Creative Commons: By Attribution 4.0.
> https://creativecommons.org/licenses/by/4.0/

Still to source: the UH-1 and voices.

| committed file | sha256 |
|---|---|
| `ak_0.m4a` … `ak_7.m4a` | `4e779a7d…`, `1511c2fe…`, `9a162434…`, `09a8da50…`, `52fe1a62…`, `fee98695…`, `93809c5c…`, `6aae7906…` |
| `m16_0.m4a` … `m16_3.m4a` | `f948d7bf…`, `c0fd1868…`, `a08c0fb8…`, `47efe7e3…` |
| `sks_0.m4a` … `sks_3.m4a` | `e26df6db…`, `343d3ad1…`, `e0574d50…`, `a3ef3dd8…` |
| `bolt_0.m4a` … `bolt_3.m4a` | `85f95523…`, `c473188b…`, `82189ccd…`, `ddd49e7a…` |
| `m79_0.m4a`, `m79_1.m4a` | `47e99090…`, `62d701f4…` |
| `rpg_0.m4a`, `rpg_1.m4a` | `1055c7a1…`, `ad79d20c…` |
| `mortar_0.m4a`, `mortar_1.m4a` | `794a73fc…`, `44893c60…` |
| `music_0.m4a`, `music_1.m4a` | `5a3767f9…`, `0c9f7e60…` |

## Sketchfab, round 2 (approved by the owner 2026-12-06, fetched 2026-12-06)

All CC BY 4.0 and downloadable, checked again through Sketchfab's public API (`/v3/models/<uid>`: licence `by`,
`isDownloadable` true) on the day they were fetched. Fetched with the owner's sign-in in Chrome, each the smallest GLB
Sketchfab offers (the one with 1k textures), into the ignored `SourceArt/sketchfab/<name>/<name>.glb`; the hashes are
also in `SourceArt/sketchfab/SHA256.txt`. Each is credited as "<model>" by <author> (Sketchfab, CC BY 4.0, the
model's link); the game's settings will need these added beside the weapons and aircraft when they are used.
#4, #8 and #11 are to be cut to about 5,000 triangles before they go in the game.
#16, the M113, was not fetched: it was approved as a reference only.

| # | use | name | model | author (Sketchfab user) | link | faces | bytes | SHA-256 |
|---|---|---|---|---|---|---|---|---|
| 1 | banana plants | `banana` | "Banana Plant" | evolveduk (`evolveduk`) | `https://sketchfab.com/3d-models/85695b82c7ba4b3497a663616cc3bf25` | 4,402 | 7,737,552 | `ccce648a517f678cd1f6e8c825a270f3a738c3873231e01fc9b5701b113ba759` |
| 2 | undergrowth | `elephantear` | "Elephant Ear Plant" | BANDANNA (`BAND_ANNA`) | `https://sketchfab.com/3d-models/9cd6cf1553844d4999530f8916991cef` | 1,514 | 1,005,612 | `74929815ae81e0031ed668ddba88a6e844d44e8356cb71ff314ca7a178c9272c` |
| 3 | palms | `coconutpalm` | "Coconut Palm" | evolveduk (`evolveduk`) | `https://sketchfab.com/3d-models/26e787f2ff2e4c0fb004c3b0210805a3` | 7,432 | 11,839,872 | `bf2efce12b8fb96e50aac9637e927aca2da21fccdacfb888449771a750470e8c` |
| 4 | palm groves | `palm2` | "Realistic Palm Tree 2 Free" | Next Spring (`NextSpring`) | `https://sketchfab.com/3d-models/d05c8ffb6ec64a7184c4b673e21f7224` | 60,764 | 5,824,168 | `432014917da7cb9eec39dfa7193c6d21c9a2ddf566a2be893cc144386b0e6508` |
| 5 | undergrowth | `tropicalplants` | "Tropical Plants Pack M02P" | MozzarellaARC (`mozzarellaARC`) | `https://sketchfab.com/3d-models/2f093afb792742438f0f7ba7eaab90f0` | 46,575 | 16,137,500 | `b77a09c1a04110cab97e9a03400ce7bbc690e9138890b7ccae025118b6c679fb` |
| 6 | LZ X-Ray's forest | `jungletree` | "Jungle Tree" | kobaltsecond (`kobaltsecond6c7d6150917a4267`) | `https://sketchfab.com/3d-models/46f83ec5f6c04abf9d509c1070f67d1e` | 30,720 | 12,884,180 | `87ba9219bf87d9d1ce10104b518660e96dbfc4857048e063d08a131b17c95444` |
| 7 | broadleaf trees | `treegn` | "Tree GN" | Node_λrt (`Node_Art`) | `https://sketchfab.com/3d-models/40da979cb23f492583ec89c4196cff4e` | 22,577 | 24,071,396 | `ae087e69edfca5245b2bb7cf66fb350521d342ff15cb3db5279a0ec58b0bedbb` |
| 8 | termite mounds | `termite` | "Termite Mound" | Chaitanya Krishnan (`chaitanyak`) | `https://sketchfab.com/3d-models/1479964b7e2a4190b107a0d2e0bc2cf8` | 64,250 | 7,362,772 | `3629840cba674e498078f22158546700567b4ab04f0c310bd5e2466b9f544a39` |
| 9 | log cover | `mossylog` | "Mossy old tree log" | Julian Malik (`julianmalik`) | `https://sketchfab.com/3d-models/c65a00ca4a174653beb4c59cb42b9143` | 20,390 | 3,577,104 | `87b258b15e09b2a39350801f9db4194f13d667fe3df7ceb07aafe95bd2497ea6` |
| 10 | log cover | `fallentree` | "Fallen Tree" | SmallpolyArt (`SmallpolyArt`) | `https://sketchfab.com/3d-models/975cf39d12074ee68cd337fa3a4d6818` | 19,999 | 1,607,736 | `78053fddfcfb31aa8fd98aa8b306955f86303ab57450df680227329c4f080c81` |
| 11 | rocks | `boulder` | "Mossy Beach Boulder Photoscan" | sixonetwo (`evan4129`) | `https://sketchfab.com/3d-models/26d9808f1ff64dc2a7e2d27bc9ab6ffe` | 72,588 | 6,438,036 | `4a0cb6d94ee3ffd234f4dda16f9a75e66ff13e13523dd986122e93c798c752b1` |
| 12 | firebase dressing | `ammocrate` | "Old Ammo Crate" | SuperMopsek (`pajamakeke`) | `https://sketchfab.com/3d-models/6a834e917e4f4194a29e9f66e6915d8a` | 1,102 | 3,326,596 | `36d12436cda15b6eb93fe3e4c477ad34e48b3d0d808e6320f9c6c551f9da9be4` |
| 13 | firebase dressing | `crates` | "Crates And Barrels" | SpatialNeglect (`jeandiz`) | `https://sketchfab.com/3d-models/5ae3c72285474862a89d69c2f2ad2246` | 7,509 | 15,010,256 | `21f02454fa86bf290ded2da18ed571b2bb11fe4981072f534295f7f05b782d74` |
| 14 | firebase dressing | `jerrycans` | "Game Ready Jerry Cans" | Liam3D (`liamch`) | `https://sketchfab.com/3d-models/01fea903b3464194a4d0eec7d9a1a5d1` | 4,728 | 10,738,628 | `78628b367c723ab77ef8eb9a30dd3e0b51c09d6b6980e68a35ee669e85914cf9` |
| 15 | firebase dressing | `tent` | "Tent" | VENIKAMEN (`venik42`) | `https://sketchfab.com/3d-models/979c0784868b4fdeb2b4563f65e0b5b4` | 5,360 | 10,653,796 | `24b29573bb9fe2aadc63530eec6abd86c55e60114552b41cbbbc2a9d197db42e` |
| 16 | armour (reference) | (not fetched) | "M113" | arc4de | `https://sketchfab.com/3d-models/7fe132c071584049b51d3569726021a0` | 65,735 | | |

## Poly Haven, close-up textures for the soldier's view (fetched 2026-12-07, not yet used)

Asked by the owner on 2026-12-07 ("we need new animations and textures"), for the soldier's view (PLAN §12.106-109),
where the camera stands 3 m from a man and his ground. All **CC0** from Poly Haven, each the 2K PNG set (colour, GL
normal, roughness, displacement) from `https://api.polyhaven.com/files/<id>`, every file's MD5 checked against the
API's, kept in the ignored `SourceArt/polyhaven/<id>/`. Nothing in the game reads them yet.

| id | author | covers | for |
|---|---|---|---|
| `stretch_poplin` | Poly Haven | fabric | the US uniform's weave as a detail normal and roughness up close (OG-107 was cotton poplin); its colour map, a lime green, is not used |
| `rough_linen` | Poly Haven | fabric | the same for the VC's black cotton and the webbing |
| `mud_forest` | eye-candy.xyz | 2.35 m | dug earth with leaves: trench walls and spoil seen from a man's height |
| `brown_mud_leaves_01` | Rob Tuytel | 1.3 m | the verge and the forest's edge up close |
| `muddy_tracks` | Amal Kumar | 2.25 m | wet tracks: the firebase's road and Rice Fields' dykes |
| `forest_leaves_02` | Rob Tuytel | 3.0 m | leaf litter for LZ X-Ray's forest floor |

| file | sha256 |
|---|---|
| `stretch_poplin/stretch_poplin_diff_2k.png` | `1963cd120367ff214d8aa1381a032294c386128be7fb1d72d690c7db26b35898` |
| `stretch_poplin/stretch_poplin_disp_2k.png` | `1c120f4ea2e190ce487c58f747f58895d3ea129f9cd05e06cad9912133c3c3e1` |
| `stretch_poplin/stretch_poplin_nor_gl_2k.png` | `f1eaad0dfdcf128c65a39ec395b885796eac8b1e6a7fd5ff53e8dcb51a5a32b2` |
| `stretch_poplin/stretch_poplin_rough_2k.png` | `75c83c146680866d66cb6e63b4e177a5a38c73374435db6da3a8678df6800bd4` |
| `rough_linen/rough_linen_diff_2k.png` | `92a274c46f24af3d7761c6722e54fec8188e3b7ef6b92dc2c874bfc0ed3d4069` |
| `rough_linen/rough_linen_disp_2k.png` | `f50d326854357cfcce3b8af26169502d7065282f787439e0b63a7fed23444a55` |
| `rough_linen/rough_linen_nor_gl_2k.png` | `1de2d1e782a54340b9a047a78382c1a0218cc1933bdffb331d6ed5fa2164e932` |
| `rough_linen/rough_linen_rough_2k.png` | `2f6e4b19ab8c26bca1ad88748185ea5e72e1fde292f3b5eccd956bb9aecabc1f` |
| `mud_forest/mud_forest_diff_2k.png` | `72aa68b16a715b7ffb1d96e343d290a346efda6bdacff4176ce5e0885844ad6d` |
| `mud_forest/mud_forest_disp_2k.png` | `ea775c25a83b90ad843dfdd2af61b388cc2ae4c3c27f9f8faa03986ac667afcb` |
| `mud_forest/mud_forest_nor_gl_2k.png` | `999d8791e94860ce4b011b8e64167f5804a5fd397bafe3b775ba76d729b3aa9a` |
| `mud_forest/mud_forest_rough_2k.png` | `ae7f8f691a8a5ae02600b3ae378f9f9637a1d07615ec94a6b93cafae8a8f2dbe` |
| `brown_mud_leaves_01/brown_mud_leaves_01_diff_2k.png` | `2c60338dd2c83276b7b6b93abb637c6fe88660d7fe034ce26ce1bbce79466071` |
| `brown_mud_leaves_01/brown_mud_leaves_01_disp_2k.png` | `a6d41eee4c01717b7b0b71e6fbd9a46b903312ee440c3ada3d3c013cafc65263` |
| `brown_mud_leaves_01/brown_mud_leaves_01_nor_gl_2k.png` | `1737073d6e4af451ed7f818c12644d7eb197bfadec14ba6ea00d17c9e043db49` |
| `brown_mud_leaves_01/brown_mud_leaves_01_rough_2k.png` | `2814ae484902295dd2b0be31662aada136350874862ec387a7b8aeb2f0454ef2` |
| `muddy_tracks/muddy_tracks_diff_2k.png` | `20b5e54d2a05320cad5ce23de24ba6ad330872b314875109a94f4c37179d259e` |
| `muddy_tracks/muddy_tracks_disp_2k.png` | `8859fb9a9b84c335dc8d8a8ad9d47a0dcdf753cde91e3b66e242522bca75c033` |
| `muddy_tracks/muddy_tracks_nor_gl_2k.png` | `db55423f311d2fdfa86b80e7d6e2bbf23c134edfcdd45a4cbdf45788583203f5` |
| `muddy_tracks/muddy_tracks_rough_2k.png` | `e2c6642335720f31d79eb8f85c94db60eaac190dc5504ad5c44ead90b286965f` |
| `forest_leaves_02/forest_leaves_02_diffuse_2k.png` | `5f572a23d6e4a7c7ea132272945f7dabb301101641083f9f490e89b1f65be4e7` |
| `forest_leaves_02/forest_leaves_02_disp_2k.png` | `97a110abde191c2cf1dd30cf93c169c9e4395792568a4a7dd3757571f5a704bd` |
| `forest_leaves_02/forest_leaves_02_nor_gl_2k.png` | `b352e89611239796aa307afd3d34a83aca77b8e2a98244e3458ec3fa5b635af2` |
| `forest_leaves_02/forest_leaves_02_rough_2k.png` | `88d0ae62b0ee124a183fcefece544f021125da709ead233717326bcb0d4baebd` |

## Mixamo, the wounded, the hit and the shaken (fetched 2026-12-07, not yet used)

Twenty clips, fetched on the owner's word ("we need new animations and textures", then "yes do it" to this list), the
same way as every batch before (`/api/v1/animations/export`, fbx7_unity, no skin, 30 fps, no keyframe reduction, on
the primary character), each checked to start `Kaydara FBX Binary`, into the ignored `Assets/_Licensed/Mixamo/<role>.fbx`.
Their `.meta` files come when Unity on the Mac imports them; nothing plays them yet. Left out as clips we have: Hit
Reaction From Rifle Crouched (`kneel_hit_b`), Rifle Run To Dying (`death_run`), Throwing Grenade While Crouched
(`kneel_grenade`). Several are unarmed (the CPR pair, the carry pair, the pointing, digging, terrified, knocked down,
getting up): the rifle fixed to the right hand will have to be slung or dropped while they play.

| role | Mixamo clip | for | sha256 |
|---|---|---|---|
| `wounded_ground` | Dying: "Laying On The Ground Dying" | a man down and alive | `f7c9f7aa1c6d296e72d04d4d03eb9ddf6b8f87ee0916b79a2aa2e93d571ad8eb` |
| `injured_walk` | Injured Walk: "Injured Walking" | the walking wounded | `576f1bc3cd4dc35593f13a16be70586990388b2d49913f389a7d13e435a05f17` |
| `injured_idle` | Injured Hurting Idle: "Injured Holding Hurt Leg Idle" | the walking wounded | `3e6437bec1f6c305961f884ea11f3237820f5aa9ea751dd507921fbbf1049d09` |
| `carry_walk` | Walking: "Walking While Carrying Someone" | a man carried to the medevac | `3edc87f2caf857e3cd84978223c4b65b14a46d187281cf0bd3739b6e399e039d` |
| `carried` | Being Carried: "Injured And Being Carried To A Safer Place" | a man carried to the medevac | `34639a2d66fcac78d5d891cf6629a8837fbcd611331d0cc081a44e4ec316d23c` |
| `cpr_give` | Administering Cpr: "Administering Cpr To A Victim On The Ground" | the medic at work | `86b520172a127ab529b08475cab4f8737ec09c0bbf4ec31ed84ba3ec4845e1ed` |
| `cpr_get` | Receiving Cpr: "Receiving Cpr On The Ground" | the medic at work | `a6c4e30e4a002861c034eecd63a8a9e0011e8e7d30bedcacbe0b08972e6ad1b4` |
| `hit_rifle` | Hit Reaction: "Hit Reaction While Holding A Rifle" | hit on his feet | `10dd9c111651b601c64fa7101b60704d6f6bac9f9e7d4d338ca244bc6ec57672` |
| `hit_run` | Hit Reaction: "Hit Reaction When Running With Rifle" | hit at a run | `3550d0bff85545f278d0d238db97a7ffa6e154b6248e44f395fa3ec4bcd09c9a` |
| `hit_walk_aim` | Walking Hit Reaction: "Hit Reaction When Walking While Aiming Rifle" | hit while advancing | `89458817e385ccad7c7b84d1930920e634dde0cedfe9f9dca7acf2a7b1c9ca6a` |
| `death_walk_aim` | Walking To Dying: "Walking While Aiming Rifle To Dying" | killed while advancing | `132818e51f62a920ca3448ce71e2ac07d044e0d7f6a0b3a1fe68549fa8daacd9` |
| `grenade_prone` | Throw Grenade: "Throw Grenade While In Prone Position" | a grenade from the ground | `2ca2cfd7e44dcf5e0552f2fcf6b9ffb8bbae5f106b7b44d850e7f10640c15027` |
| `grenade_run` | Run And Throw Grenade: "Throw Grenade While Running" | a grenade on the move | `acd11630686f601b92123488365383afa3639752e312e3d1920e297c0c58c775` |
| `charge_point` | Charge: "Pointing Onward Charge" | a leader sending men on | `6792d24fe045b37168466e314f6b1a317654ce63fe8dcf028d55c348d235b3b8` |
| `kneel_point` | Kneeling Pointing: "Kneeling To Pointing" | a leader pointing out a target | `ab37664cd1995d72857fa5e7c7183329bc6ac02352042d9bf5e1e2304bcc4e56` |
| `terrified` | Terrified: "Being Terrified While Standing" | a man the Shock rule breaks | `91ce5c359bd0e5a3e45470f82e9fb9dcdbaea33c0d1425422f1951e1f143e6b6` |
| `dig` | Digging: "Digging Hole With Shovel" | digging in (Emplace) | `20a906eb7d56ea06a775bd5142b230b124b5da8dfacf40210e5b9aadcad6b5ad` |
| `crawl_fear` | Crawling Backwards: "Frantically Crawling Backwards On Stomach" | a man the Shock rule breaks | `d16996ca6f6c4b369164fabd694ecd19f7a3ab7ddb5a6620b8c41a8b346bb5b5` |
| `knocked_down` | Knocked Down: "Knocked Down To Stomach" | a blast that does not kill | `5b864a16b35a73744902e3deccb54f01104afaa1e18b61643e08795681714919` |
| `get_up` | Getting Up: "Getting Up From Being Knocked Down On The Ground" | a blast that does not kill | `0c990fee836f7d4dab88b8debd0d65ca5bf75db4a08a34299b0f14fc0a2e1546` |
