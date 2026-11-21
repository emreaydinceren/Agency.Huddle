# Avatar pixel art

The generator for the Avatar Library that ships with the app (`src/Huddle.App/AvatarLibrary`):
252 pixel-art avatars, their PNGs and `master.json`. The script is the source of truth. The
PNGs and `master.json` are its output, and are never edited by hand.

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

Needs Python 3 and Pillow (`pip install pillow`). The committed files were written with Pillow 12.2.0;
the PNG encoder's compressed bytes can differ between Pillow and zlib versions, so another version may
rewrite every PNG with identical pixels. Regenerate with the same version to keep the diff to the files
you meant to change. From the repository root:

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

- **A colour or a shape:** edit the palettes (`SKINS`, `HAIRS`, `OUTFITS`, `FRAMES`) or the drawing
  functions, rerun, and look at `--sheet` before committing. Bump `GENERATED` so `master.json` says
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

Each avatar is painted in layers on a 32 × 32 grid: hair behind the head, the body and neckline,
the head and face, the fringe, the hair's edge, the facial hair, then glasses on top. A full beard
runs from the sideburns down the jaw, rounded under the chin to row 21 with a two-pixel chin shadow,
so the head keeps a neck. A goatee covers the chin and tapers onto the neck, with a row of skin
between it and the lip (drawn right under the lip, the two read as one big red mouth); joined to
a mustache, it wraps the corners of the mouth. A bald head is skin up to where the hair's outline
would be (`BALD_CROWN`), with a shine on the left and shade on the right, and no hair: the head is shaved. Wearers of glasses have no brow row, because the top of the frame sits right
under it. An outline is added around the whole figure. Hair gets a darker edge where it meets skin,
and where brown hair meets the darker skin (close in tone) that edge is drawn in the outline colour
so the two stay apart.

A mustache sits on the mouth row and moves the lip one row down, which keeps a row of skin between
it and the glasses; the lip is toned 45% into the hair colour so it does not glare. A goatee alone
leaves the lip where it is. Men's jaws are square, with a chin two pixels wider than the neck. A face
with a mustache and no full beard keeps full width through the mustache row too (`MUSTACHE_HEAD`):
the plain men's jaw narrows on that row and read as a point under the lip. The hair colour is
stepped darker until it stands off the skin (`facial_tones`), with two exceptions: black stays at
its own base (anything darker is darker than the outline, and hair, beard and outline fuse), and
blonde is a shade darker than the hair on every skin, textured with the hair's own colour and set
off by an edge where it meets skin (`BEARD_EDGE`), as the hairline is. Stepping blonde until it
stood off the skin left it far darker than the hair: a muddy olive on tan skin. Frames take a per-skin tone where the default is too close in
brightness to the skin (`FRAME_OVERRIDES`): silver is darker on fair and lighter on tan, and red is
brighter on darker skin.

A lens is the skin lightened a fixed step towards `LENS`, so it reads as glass. Fair skin is
nearly as bright as `LENS`, so lightening it left near-white lenses that read as the whites of big
eyes; on skin with less than 40 of brightness headroom the lens is the skin tinted cool
(`GLASS_TINT`) instead.

Women have a lash pixel at each eye and a scoop neck; men a crew neck, and some facial hair.
There is no blush: it was the most stereotyped cue and barely showed on darker skin.

The darker skin is a warm mid-dark brown, read off photos of dark-skinned faces in even light, with
a lip darker than the skin. It also has a highlight on the forehead, the bridge of the nose and the
cheekbones (`HIGHLIGHTS`), which is what gives those faces their shape in a photo. The first darker
tone was below even the photos' shadows, so eyes, brows, lips and black beards sank into it. Fair and
olive faces have no highlight: their dark features carry them. Frame colours there were checked
against this skin and kept: red and blue are close to it in brightness but read by saturation. The PNG is that
grid scaled 8 times with nearest-neighbour, so the pixels stay square.
