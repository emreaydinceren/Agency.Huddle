# Avatar art

The generator for the Avatar Library that ships with the app (`src/Huddle.App/AvatarLibrary`):
252 illustrated avatars in the style of a 3D-animated film, their PNGs and `master.json`. The
script is the source of truth. The PNGs and `master.json` are its output, and are never edited by
hand.

The folder and the file names still say `pixel`: the set began as pixel art. The names stayed
when the art changed, because the hiring pool, the Seeder and the tests name the files, and a
rename would have changed every one of them for no gain.

## The set

Every combination of these is drawn six times: 2 × 3 × 7 × 6 = 252 avatars, so each gender ×
skin group holds 42 (`PER_GROUP`).

| Attribute | Values |
| --- | --- |
| Gender | man, woman |
| Skin | fair, olive, darker (recorded as `fair`, `tan`, `dark` so the picker's Light / Tan / Dark buttons find them) |
| Outfit colour | black, blue, red, pink, white, beige, gray |

**Full cover comes first.** Each gender × skin group holds every covered look at least once
(`covered_looks`): each hair colour the skin allows, in short, medium and long hair, with glasses
and without; for men also a shaved head with glasses and without. So any combination of the hair
colour, hair length and glasses filters finds a face for each gender and skin, and
`BundledLibrary_CoversEveryHairAndGlassesLookPerSkin` pins it. That is 24 looks per group on fair
and olive skin (four colours), 18 on darker skin (no red), plus 2 bald looks for men.

**The rest are weighted.** The avatars left in a group after its covered looks take a hair colour
weighted by skin, so the hair stays believable for the face: natural red hair is rare outside fair
skin and blonde is rare on darker skin (`HAIR_COLOR_COUNTS`, relative weights; a zero also means the
colour is not a covered look on that skin):

| Skin | Blonde | Brown | Black | Red |
| --- | --- | --- | --- | --- |
| fair | 5 | 6 | 4 | 6 |
| olive | 3 | 8 | 8 | 2 |
| darker | 1 | 8 | 12 | 0 |

and a hair length and glasses (or not) by ratio. Frame colour, outfit and facial hair are spread
over the whole group by ratio:

| Attribute | Men | Women |
| --- | --- | --- |
| Hair length | 45% short, 20% medium, 15% long, 20% bald | 25% short, 35% medium, 40% long |
| Glasses | 40% none, 20% each red, blue and silver frames | same |
| Facial hair | 40% none, 10% mustache, 25% full beard (always with a mustache), 10% goatee, 15% goatee and mustache | none |

Gender is the `gender_presentation` field and never a tag: the app does not show it or filter on
it, and reads it only to give a picture drawn for a new Agent a first name that fits
(`src/Huddle.App/Agents/NameGenders.json`). Each facial-hair feature is its own tag, so the picker's `mustache` chip finds every face with one:
a full beard is tagged `beard` and `mustache`, a goatee and mustache `goatee` and `mustache`. A bald
man is shaved, with no hair on his head at all. He is tagged `bald` instead of a hair length and a
hair colour, so a hair colour chip never finds him; his brows and facial hair still take the colour.

The counts are exact (largest remainder), and who gets which value is a shuffle seeded by `SEED`,
so every run writes byte-identical files. Two last passes swap only what coverage does not depend
on (outfit, frame colour, facial hair) between avatars of the same gender and skin: `repair` until
no colours clash (red hair never has red frames or a red top), and `make_distinct` until no two
avatars share an accessible name, a man and a woman included, since the name leaves gender out.
The swaps keep every count and every covered look exact. There are no black frames: they fused with dark hair, the outline and the eyes,
so they read as a bar on fair skin and vanished on darker skin. Silver reads on every skin and hair.

## Regenerate

Needs Python 3 and Pillow (`pip install pillow`), and nothing else: no SVG renderer. The committed
files were written with Pillow 12.2.0; the resampling and the PNG encoder's compressed bytes can
differ between Pillow and zlib versions, so another version may rewrite every PNG. Regenerate with
the same version to keep the diff to the files you meant to change. A run takes about 15 seconds.
From the repository root:

```powershell
python tools/avatar-pixel-art/generate.py
```

That rewrites every PNG and `master.json` in `src/Huddle.App/AvatarLibrary`. Then:

1. Delete any PNG the script reports as not in `master.json`. It exits 1 when there is one.
2. Run `dotnet test Huddle.slnx --` (the trailing `--` is required). `BundledAvatarLibraryTests`
   pins the count, the 256 × 256 size, that the folder holds exactly the indexed files, that every
   accessible name is unique and that every covered look exists.
3. If a file name disappeared, fix what names it: the job suggestions in
   `src/Huddle.App/HiringPool/hiringpool.json` (`BuiltinTeamTypesTests.Pool_Avatars_ExistInTheAvatarLibrary` checks every one exists)
   and the seeded agents in `src/Huddle.Seeder/Scenarios` (`SeedAvatarTests`).

Options:

| Option | Writes |
| --- | --- |
| `--out <folder>` | The PNGs and `master.json` somewhere else, for example a library of your own for `Team:AvatarLibrary:Dir` |
| `--svg-dir <folder>` | Each avatar as an SVG as well. The app never serves SVG (`AvatarImage.cs`), so these are for viewing or editing only |
| `--sheet <file.png>` | A contact sheet of all 252, for reviewing a change at a glance |

## Changing the art

- **A colour or a shape:** edit the palettes (`SKINS`, `HAIRS`, `OUTFITS`, `FRAMES`, `EYES`) or the
  drawing functions, rerun, and look at `--sheet` before committing. Look at the sheet at its own
  size too, not only zoomed in: in the app most avatars are 24 to 50 pixels across. Bump `GENERATED` so `master.json` says
  when the art changed.
- **A new value** (an eighth outfit colour, a fourth skin): add it to its table. The file numbers
  and the shuffles then change for many existing avatars, so step 3 above matters: a suggestion
  or a seeded agent may now point at a different face. A hair colour also needs a row of counts in
  `HAIR_COLOR_COUNTS` that still sums to 21 per skin.
- **A new skin tone word:** `skin_tone` must be one `SkinGroups.cs` maps, or the avatar appears
  only under **All**. A new word needs a code change and a test there.
- **`SEED`:** changing it reshuffles hair colour, hair length, glasses and facial hair. Leave it
  alone unless that is the point.

## How a picture is drawn

Each avatar is a head-and-shoulders portrait in a 240-wide drawing space. The PNG shows the square
`VIEW` of it, from just above the crown to the shoulders, so a circle crop in the app frames the
face. Shapes are SVG-like paths (`M`, `L`, `C`, `Q`, `Z`, see `path`) flattened to points, and
`Painter` fills and strokes them with Pillow alone. It paints at `SUPERSAMPLE` times the PNG size
and scales down with premultiplied alpha and Lanczos, so every edge is smooth and the transparent
background does not darken it. A gradient (`Linear`, `Radial`) is computed on a coarse grid over the
shape's bounding box and scaled up: it is smooth anyway, and that keeps a run fast.

`draw` paints the layers in this order, each covering the ones before:

1. **Hair behind the head**, down past the shoulders for long hair.
2. **The body:** shoulders shaded across from a light accent to the outfit's shade, a scoop neck for
   women and a crew neck for men, the neck, and a shadow under the chin.
3. **The head:** ears, then the face with a radial gradient lit from the upper left. A bald head is
   taller (`BALD_HEAD`), with a shine on the crown: it is shaved, with no hair at all.
4. **A full beard**, round the jaw, before the features so the mouth sits on top of it.
5. **The features:** big eyes (white, iris, pupil and two catchlights; women also have a lash flick at
   each corner), brows, nose and mouth.
6. **A mustache or goatee** over the mouth. A mustache moves the mouth down, so the two never merge.
7. **Glasses:** red frames are rounded rectangles, blue and silver ones round, each lens a faint
   white tint with one glint. The brows lift above the frame when glasses are worn.
8. **Hair in front:** the fringe and the strands that fall past the face. A man's short hair is a
   cap with sideburns and his medium hair a crown of curls; long hair, and a woman's medium hair,
   parts in the centre with a lock down each side (`curtain`).

The iris takes one of the skin's `EYES`, picked by a checksum of the file name (`eye_colour`). It is
not in `master.json`, and a rerun never changes it, so it never moves another avatar's look.

Brows and facial hair take the hair colour stepped darker until it stands off the skin
(`facial_tones`), with two exceptions. Black stays at its own base, since anything darker fuses with
the outline. Blonde is a shade darker than the hair on fair skin, and the hair's own dark tone,
deepened, on tan and darker skin, where the lighter shade sank into the face and read as a gold
ring. Brown hair on darker skin, close to it in tone, is drawn a step darker for the same reason.
Frames take a per-skin tone where the default is too close in brightness to the skin
(`FRAME_OVERRIDES`): silver is darker on fair and tan skin, and red is brighter on darker skin.

The darker skin is a warm mid-dark brown, read off photos of dark-skinned faces in even light, with a
lip darker than the skin. It has a highlight on the forehead and the cheekbones (`HIGHLIGHTS`), which
is what gives those faces their shape. Fair and olive faces get a soft blush instead, on men and
women alike, so it is not a gender cue.

Each PNG is full RGBA, about 32 KB, and the whole set is about 8 MB, far under the 500 KB a picture
may be. It is never reduced to a palette: quantising to 256 colours left blotches on the skin and
bands across the tops, and saved too little to be worth it.
