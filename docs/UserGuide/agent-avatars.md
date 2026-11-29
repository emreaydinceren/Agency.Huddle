# 🎨 Agent avatars

Part of the [Huddle user guide](../Huddle.UserGuide.md).

Change an Agent's avatar to initials, a short label or an image, and pick a picture from the library.

## Changing an avatar

Select the avatar at the top of an Agent's card. It does this in every mode:
viewing, editing and creating. An **Edit** (✎) mark appears on it when you point at it
or tab to it. A window titled with the Agent's name, such as **Alan's avatar**, opens
with four choices, each showing a small avatar of what it gives. A label or an uploaded
image you have not set yet shows an icon in a dashed outline. **Upload an image** is
selected when the avatar has nothing stored yet:

- **Initials of the name** shows the letters Huddle makes from the Name.
- **A short label** shows up to six characters you type instead (the small avatar in rows and the sidebar shows the first three). The **Choose an emoji** button at the end of the box picks an emoji.
- **Image from the library** shows one of the ready-made pictures. Press
  **Choose from library** to pick one (see the next section). Until you do, it shows a
  sample: one library picture at random. The choice cannot be selected until it holds a
  picture of its own. It appears only when a library is set up.
- **Upload an image** shows a picture of your own. **Upload…** takes a PNG, JPEG or
  WebP file of up to 512 KB.

A saved picture opens on the choice it came from. A library picture saved before Huddle
recorded this, or opened while no library is set up, opens on **Upload an image**. A new
picture replaces the saved one in the window: if you then switch to another choice, the
new picture is dropped and neither is kept (**Cancel** leaves the avatar as it was).

Under either image choice, **Remove image** takes the picture away again.

The round picture at the top of the window previews your choice as you make it.
Initials and a label sit on a **Background** colour. Set it by pressing a swatch
in the palette in the window; the swatch for the current colour is highlighted.
**Use the theme colour**, under the palette once a colour is set, goes back to the
theme's colour. An image covers the background, so the palette is hidden while an
image choice is selected. A colour you chose earlier is kept, and is there again if
you go back to initials or a label.

A new Agent starts with a colour of its own: when you open **New agent**,
Huddle picks a random swatch from the same palette, so a new card is not a row of
identical circles. It is written with the Agent when it is hired, and you can change it in the window like any other. Agents that
already exist, and any created some other way, keep the theme's colour until you
press a swatch.

What the window's last button does depends on where you opened it:

| Opened from | The button reads | When it is written |
| --- | --- | --- |
| Creating or editing an Agent | **Apply** | The new avatar shows on the card at once, but nothing is written until you select **Add agent** or **Save** on the card. **Cancel** on the card throws it away. |
| Viewing an Agent | **Save** | The card has no Save of its own, so the avatar is written as soon as you select it. |

**Cancel**, the close button and the **Esc** key leave the avatar as it was.

## Choosing an avatar from the library

Press **Choose from library** under **Image from the library**. The pictures take the
window's place, under the title **Choose an avatar**, with a **Back** button that
returns to your choices as you left them.

- **Narrow the pictures.** Press a skin tone (**All**, **Light**, **Tan** or
  **Dark**). Type a word in the search box, such as `beard` or `glasses`: each
  word must match the start of a word of any tag, so `red hair` also finds red
  tops and red glasses. To get exactly one tag, press it instead. Press a tag to
  select it; the cloud shows the 12 most used, and **Show all** shows the rest.
  Selections combine: two tags show only pictures with both.
- **Selected chips move to the left.** Each one has an **X**. Press the X to
  turn it off, and it returns to its place. **Clear all** turns everything off.
- **Pick a picture.** Select it, and the window goes back to your choices. It
  shows the picture and says **New image selected (not yet saved)**.
  Select **Apply** (or **Save**, when you opened it from a viewed Agent) to
  keep it, or **Cancel** to keep your old avatar. On your own avatar, from
  **Change avatar** in **Settings › Profile**, the picture is saved at once.

The library comes with Huddle: 252 illustrated people, in the repository in
`src/Huddle.App/AvatarLibrary`, used as they are with nothing to set up.

<details>
<summary>Using a library of your own</summary>

To use a library of your own instead, set `Team:AvatarLibrary:Dir` to its folder
(it needs a `master.json` and the pictures, like the bundled one). If you set it
to a folder that does not exist there is no library at all and no button, which
is how to switch the library off; uploading an image works either way. A
picked picture is copied, so the Agent keeps it even if the library is later
moved or deleted.

</details>

## See also

- [Working with Agents](agents.md): editing an Agent and saving its card.
- [Settings](settings.md): your own avatar under **Settings › Profile**.
