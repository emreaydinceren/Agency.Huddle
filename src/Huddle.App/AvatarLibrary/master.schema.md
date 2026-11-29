# master.json schema

`master.json` indexes every avatar PNG in this folder: 252 illustrated avatars, one record per PNG.

**Generated — do not edit by hand.** The PNGs and `master.json` are written by
`tools/avatar-pixel-art/generate.py`. To change the set, change that script and rerun it; see
`tools/avatar-pixel-art/README.md`.

## Root object

| Field | Type | Description |
|---|---|---|
| `description` | string | What the file is. |
| `generated` | string | Date the art was last changed, `YYYY-MM-DD`. A constant in the generator, so a rerun is byte-identical. |
| `generator` | string | Repository path of the script that wrote this file. |
| `count` | integer | Number of records in `avatars`. |
| `notes` | string[] | Short reading notes. |
| `vocab_counts` | object | Counts of each value for `skin_tone`, `gender_presentation`, `hair_length`, `hair_color`, `glasses_color`, `facial_hair` and `outfit_color`. `glasses_color` counts `none` for no glasses. |
| `distinct_tags` | string[] | Sorted list of every tag except the `skin-` ones. |
| `avatars` | object[] | The avatar records, described below. |

## Avatar record (`avatars[]`)

| Field | Type | Description |
|---|---|---|
| `id` | integer | Sequential id, starting at 1. |
| `file` | string | PNG file name in this folder. Pattern: `pixel-avatar_<skin>_<m or f>_<nn>.png`, `nn` from 01 to 42. Unique. |
| `skin_tone` | string | One of `fair`, `tan`, `dark`: the words the picker's **Light**, **Tan** and **Dark** buttons map (`SkinGroups.cs`). The art calls them fair, olive and darker. |
| `gender_presentation` | string | `man` or `woman`. Never a tag and never shown or filtered on: the app reads it only to give a picture drawn for a new Agent a first name that fits (`Agents/NameGenders.json`). |
| `hair` | string | Length and colour, for example `long blonde`, or `bald`. |
| `hair_length` | string | `short`, `medium`, `long` or `bald`. Only men are bald: a shaved head with no hair on it. |
| `hair_color` | string | `blonde`, `brown`, `black` or `red`. A bald man still has one: it colours his brows and facial hair, but is not tagged. |
| `glasses` | boolean | True if the avatar wears glasses. |
| `glasses_color` | string or null | `red`, `blue` or `silver`; null without glasses. |
| `facial_hair` | string | `none`, `mustache`, `beard` (a full beard, always with a mustache), `goatee` or `goatee mustache`. Always `none` for women. |
| `outfit` | string | For example `red top`. |
| `outfit_color` | string | `black`, `blue`, `red`, `pink`, `white`, `beige` or `gray`. |
| `tags` | string[] | Flat searchable list, see below. |

### `tags`

In this order: `skin-<tone>`, then `<length> hair` and `<colour> hair` (or `bald` alone, so a
hair colour filter never finds a bald head), `<colour> top`, then `glasses` or `no-glasses`, then
`<colour> glasses` when there are glasses, then one tag per facial-hair feature:

| `facial_hair` | Tags |
|---|---|
| `none` | none |
| `mustache` | `mustache` |
| `beard` | `beard`, `mustache` |
| `goatee` | `goatee` |
| `goatee mustache` | `goatee`, `mustache` |

So the `mustache` tag finds every face with one. There is no gender tag.

## Image files

- PNG with an alpha channel, 256 × 256, full RGBA (no palette): a head-and-shoulders portrait in the
  style of a 3D-animated film, drawn four times oversize and scaled down so the edges are smooth.
- The background is transparent.
- The `pixel-avatar_` prefix in the file names is left over from the pixel-art set this replaced. It
  stays because the hiring pool and the Seeder name the files.

## Example record

```json
{
 "id": 2,
 "file": "pixel-avatar_fair_m_02.png",
 "skin_tone": "fair",
 "gender_presentation": "man",
 "hair": "short blonde",
 "hair_length": "short",
 "hair_color": "blonde",
 "glasses": true,
 "glasses_color": "red",
 "facial_hair": "goatee mustache",
 "outfit": "gray top",
 "outfit_color": "gray",
 "tags": ["skin-fair", "short hair", "blonde hair", "gray top", "glasses", "red glasses", "goatee", "mustache"]
}
```
