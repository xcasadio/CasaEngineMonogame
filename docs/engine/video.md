# Video playback

> **Status:** Implemented
> **Verified against:** `60a9022ff`; the camera track on the clock of a video, in seconds (ADR-0393), against `5a4351c74`; the order of the index against `f2d00d581` + this change (code); the shared order of the translucent sprites and meshes (ADR-0571) against `866f948c3`
> **Verification:** code, build, tests, manual check missing
> **Summary:** MDEC video playback from the `.mdecvideo` container: the decoder specification, container format, `MdecVideoPlayer` with its WAV audio track, the MGUI `Video` element, skipping, the `PlayVideo` cut-scene action and the world `VideoSpriteComponent` with its cut-scene actions.
> **Code:** `CasaEngine/Framework/Video/`, `CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs`, `CasaEngine/Framework/UI/Backend/MonoGame/Assets/CasaUIAssetProvider.cs`, `MGUI/MGUI.Core/UI/MGVideo.cs`

The engine plays videos stored in the `.mdecvideo` container: a header, an offset table and one MDEC-compressed picture per frame (see [ADR-0128](../decisions/0128-the-engine-plays-mdec-videos-through-a-video-element.md)). Section 1 is the written specification the decoder follows, written before any code; the other sections describe what the engine delivers around it. The audio section of the container is played, and is the clock of the picture ([ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md), section 3.1).

Sections:

1. [MDEC bitstream](#1-mdec-bitstream): the decoder specification.
2. [Container](#2-container).
3. [Player](#3-player).
4. [The `Video` element](#4-the-video-element).
5. [Skipping](#5-skipping).
6. [The `PlayVideo` cut-scene action](#6-the-playvideo-cut-scene-action).
7. [Limits](#7-limits).
8. [Measure](#8-measure).
9. [The world video component](#9-the-world-video-component).

## 1. MDEC bitstream

> **PSX imitation:** this feature reproduces a PlayStation hardware behaviour (the BS frame format and bit reader, the DC and AC codes and MDEC words, dequantisation with the zig-zag scan, the IDCT, and the YCbCr to RGB conversion with the macroblock order). See [the PSX imitations report](../audits/retrodoc-psx-imitations.md), system S21. The frame rate is not an imitation.

### 1.0 Sources and conventions

Public sources only. Every rule below is written in the engine's own words and carries the section it comes from.

| Tag | Source |
|---|---|
| **[M]** | psx-spx, "Macroblock Decoder (MDEC)": https://psx-spx.consoledev.net/macroblockdecodermdec/ , with the sub-section named after the tag (for example `[M: data input format]`). |
| **[BS-H]** | psx-spx, "CDROM File Formats", section "BS Compression Headers": https://psx-spx.consoledev.net/cdromfileformats/ |
| **[BS-DC]** | same page, section "BS Compression DC Values". |
| **[BS-AC]** | same page, section "BS Compression AC Values" (including its notes). |
| **[BS-V]** | same page, section "BS Compression Versions" and the introduction of "BS Files". |

A rule marked **engine choice** is not given by psx-spx, or psx-spx leaves a point open or says the hardware is not reproduced bit for bit. The engine fixes the behaviour here, and tests prove that formula. A rule marked **engine choice** is never claimed to match any particular disc or reference player; section 1.12 lists the choices a comparison against a reference could contradict.

Notation: `u16` is an unsigned 16-bit value, `s10` is the 10-bit two's-complement value held in the low 10 bits of a word (range -512..+511), `>>` on a signed integer is an arithmetic (flooring) shift, all arithmetic is on 32-bit signed integers unless stated.

### 1.1 Data flow

A frame goes through five stages. Each stage is a pure function of its input, with no state kept between frames.

1. **Bitstream to words** (sections 1.3 to 1.6): the Huffman-coded bitstream becomes 16-bit "MDEC words", the units the hardware decoder consumes: one DC word, zero or more run-length (RLE) words and one end-of-block word per block.
2. **Words to coefficients** (1.7, 1.8): dequantisation and zig-zag un-scan give an 8x8 block of coefficients.
3. **Inverse transform** (1.9): integer 8x8 IDCT.
4. **Colour** (1.10): six blocks of a macroblock become 16x16 RGB pixels.
5. **Placement** (1.11): macroblocks are placed in the picture and cropped to the displayed size.

### 1.2 Frame header

`[BS-H: BS v1/v2/v3 header]`. A frame is a BS picture: an 8-byte header followed by the bitstream. Fields are little-endian.

| Offset | Size | Meaning | Rule |
|---|---|---|---|
| 0 | `u16` | Size of the expanded MDEC data in 32-bit words, rounded up to a multiple of 0x20 words. | **Engine choice**: not interpreted and not validated. The picture size comes from the container, and the end of the frame is found by counting macroblocks (1.6). |
| 2 | `u16` | Identifier, always `0x3800`. | Any other value is an error. |
| 4 | `u16` | Quantisation scale, 0..0x3F. It is the value that the hardware reads in bits 15..10 of every DC word. | A value above 0x3F is an error. |
| 6 | `u16` | Version: 1, 2 or 3. Version 2 is the most common. | Any other value is an error. |
| 8 | - | Bitstream. | |

Versions 1 and 2 are decoded identically; version 1 only differs because its encoder produced a malformed escape code (1.5). Version 3 differs by coding the DC values (1.4). `[BS-V]`

The encrypted variants and the other header layouts listed in `[BS-H]` (versions 0, `iki`, `fraquant`, `ea`, raw MDEC) are **not supported**: a version field of 0 or above 3 is an error. `[BS-H: encrypted v2/v3]` says a value of 3 or less in this field means "not encrypted".

### 1.3 Bit order and reading

`[BS-V: BS Files introduction]`: for versions 1, 2 and 3 the first bit of the stream is bit 15 of the first 16-bit halfword. The stream is read as a sequence of little-endian `u16` halfwords starting at byte 8 of the frame, and bits are consumed from bit 15 down to bit 0 of each halfword before the next halfword is started.

A code that is longer than the bits remaining in the frame is an error that names the frame. **Engine choice**: a trailing odd byte (half a halfword) is ignored; peeking beyond the end for a table lookup reads zero bits, and only consuming them is an error.

### 1.4 DC value of a block

Every block starts with a DC code. A macroblock holds six blocks in the order **Cr, Cb, Y1, Y2, Y3, Y4** (`[BS-V: macroblock ordering]`, `[BS-DC: block order]`, `[M: macroblock layout]`).

The result of the DC code is a **DC word**: `(quantScale << 10) | (dc & 0x3FF)`, where `quantScale` is the header field of 1.2 and `dc` is the 10-bit signed DC value.

#### Versions 1 and 2 `[BS-DC: DC v1/v2/ea]`

* The DC is 10 raw bits, interpreted as `s10` (range -0x200..+0x1FE).
* The pattern `0111111111` (value +0x1FF) is **end of frame** and takes the place of the Cr DC of a macroblock.
* The psx-spx text writes `QuantDC = DC + Quant * 0x400`. **Engine choice**: the engine forms the word by placing the 10 raw bits in bits 9..0 and the scale in bits 15..10, which is what the word layout `[M: data input format]` (bits 15-10 scale, bits 9-0 DC) requires and which equals the written sum for a non-negative DC.
* **Engine choice**: the end-of-frame meaning of `0111111111` is recognised only where a Cr block is expected. Elsewhere the same 10 bits are an ordinary DC value.

#### Version 3 `[BS-DC: DC v3]`

The DC is coded as a Huffman-coded difference to the previous DC of the same component. There are three predictors: Cr, Cb, and one shared by Y1..Y4 (also across macroblocks). All three start at 0 at the start of the frame.

Code tables. `s` is the sign bit (0 = negative, 1 = positive), `n...` are magnitude bits. The difference is added to the predictor and the result becomes the new predictor and the DC; offsets are written in the stream in units of 4, so the real difference is `value * 4`.

| Cr and Cb code | Y1..Y4 code | Value |
|---|---|---|
| `00` | `100` | 0 |
| `01s` | `00s` | magnitude 1 |
| `10sn` | `01sn` | magnitude 2..3 |
| `110snn` | `101snn` | magnitude 4..7 |
| `1110snnn` | `110snnn` | magnitude 8..15 |
| `11110snnnn` | `1110snnnn` | magnitude 16..31 |
| `111110snnnnn` | `11110snnnnn` | magnitude 32..63 |
| `1111110snnnnnn` | `111110snnnnnn` | magnitude 64..127 |
| `11111110snnnnnnn` | `1111110snnnnnnn` | magnitude 128..255 |
| - | `11111110` | unused |
| `111111110` | `111111110` | unused |
| `1111111110` | `1111111110` | unused |
| `1111111111` | `1111111111` | end of frame |

Reading of the magnitude. psx-spx writes the ranges as "-(03h..02h)" for the negative side and "+(02h..03h)" for the positive side of the row `10sn`, and says the `n` bits index the range of the row. **Engine choice**, consistent with the listed ranges and with the usual coding of a signed magnitude class: for a row with `k` magnitude bits (`k` = 0 for the row `01s`/`00s`, 1 for `10sn`, and so on), let `n` be the `k` bits read as an unsigned number. Then

* `s = 1`: `value = (1 << k) + n` (positive, ascending);
* `s = 0`: `value = n - ((2 << k) - 1)` (negative; `n = 0` is the largest magnitude, so row `10sn` gives -3 then -2).

The largest difference is `255 * 4 = 0x3FC`, which matches the statement "the offsets cover -3FCh..+3FCh".

Wrap. `[BS-DC: DC v3, wrap rules]` describes two behaviours: older decoders work on 11 bits, newer decoders keep 10 bits (`quant * 0x400 + (dc & 0x3FF)`). **Engine choice**: the 10-bit rule. The predictor is kept modulo 1024 (`predictor = (predictor + value * 4) & 0x3FF`), and the DC word is built from that. This agrees with the older rule for every DC an 11-bit decoder could represent.

End of frame (`1111111111`) is recognised where a Cr code is expected. **Engine choice**: the same bits at any other block of a macroblock are an error, since a frame cannot end in the middle of a macroblock.

The `unused` codes are errors.

### 1.5 AC codes of a block

After the DC, the block holds AC codes until the **end-of-block** code `10`. `[BS-AC: Huffman codes for AC values BS v1/v2/v3/iki]`. All versions use the same codes; they only differ by the escape peculiarity of version 1. `[BS-AC: notes]`

Each code produces one 16-bit MDEC word `(run << 10) | (level & 0x3FF)`: `run` (bits 15..10) is the number of zero coefficients to skip, `level` (bits 9..0) is the `s10` value. For a code with a sign bit `s`, the table gives the word for a positive level; when `s = 1` the level is negated (and masked to 10 bits). `x...` are index bits, read as an unsigned number that selects the entry of the word list (first entry = index 0).

| Code | Words, by index | Notes |
|---|---|---|
| `10` | `FE00` | end of block |
| `11s` | `0001` | |
| `011s` | `0401` | |
| `010xs` | `0002`, `0801` | |
| `0011xs` | `1001`, `0C01` | |
| `00101s` | `0003` | |
| `00100xxxs` | `3401`, `0006`, `3001`, `2C01`, `0C02`, `0403`, `0005`, `2801` | |
| `0001xxs` | `1C01`, `1801`, `0402`, `1401` | |
| `00001xxs` | `0802`, `2401`, `0004`, `2001` | |
| `000001` + 16 bits | the 16 bits, as is | escape, see below |
| `0000001xxxs` | `4001`, `1402`, `0007`, `0803`, `0404`, `3C01`, `3801`, `1002` | |
| `00000001xxxxs` | `000B`, `2002`, `1003`, `000A`, `0804`, `1C02`, `5401`, `5001`, `0009`, `4C01`, `4801`, `0405`, `0C03`, `0008`, `1802`, `4401` | |
| `000000001xxxxs` | `2802`, `2402`, `1403`, `0C04`, `0805`, `0407`, `0406`, `000F`, `000E`, `000D`, `000C`, `6801`, `6401`, `6001`, `5C01`, `5801` | |
| `0000000001xxxxs` | `001F`, `001E`, `001D`, `001C`, `001B`, `001A`, `0019`, `0018`, `0017`, `0016`, `0015`, `0014`, `0013`, `0012`, `0011`, `0010` | |
| `00000000001xxxxs` | `0028`, `0027`, `0026`, `0025`, `0024`, `0023`, `0022`, `0021`, `0020`, `040E`, `040D`, `040C`, `040B`, `040A`, `0409`, `0408` | |
| `000000000001xxxxs` | `0412`, `0411`, `0410`, `040F`, `1803`, `4002`, `3C02`, `3802`, `3402`, `3002`, `2C02`, `7C01`, `7801`, `7401`, `7001`, `6C01` | |
| `000000000000` | - | unused: error |

Check done while writing this table: the codes are prefix-free and, with the escape prefix `000001`, fill the code space except for the unused 12-zero prefix; every row lists exactly `2^(number of x bits)` words.

Escape. `[BS-AC, rows "Escape: raw 16-bit value"]`: the 6-bit prefix `000001` is followed by 16 bits, which are the MDEC word as is (6-bit run, 10-bit level), for any version.

* **Version 1.** `[BS-AC, row "level=0 nonsense code"; BS-V: BS v1]`: the version 1 encoder wrote escapes with a run `N` and a level of 0, which carry no coefficient. psx-spx says a decoder may treat them as "add N+1 to the run of the next code", or drop them when the next code is the end of block. **Engine choice**: no special case in the bit reader. The escape word is passed on like any other word; in the dequantiser (1.7) a word with level 0 moves the position by `run + 1` and writes a zero, which gives exactly the output of both behaviours described by psx-spx.
* **Engine choice**: an escape whose 16 bits are `FE00` ends the block, like the code `10` (this is what the word means to the hardware, `[M: data input format]`).

End of block. A block ends at the first end-of-block word. `[BS-V: BS v1/v2/v3]` and `[BS-AC]` give an end-of-block code to every block. **Engine choice**: the end-of-block code is required: a block whose 63 AC positions are full still has to be followed by it (the hardware accepts a missing end-of-block word for a full block, `[M: data input format]`, but the Huffman stream gives each block its terminator). An AC word that moves the position past 63 and has a non-zero level is an error (1.7).

### 1.6 End of frame

* The frame size in macroblocks is `ceil(width / 16) * ceil(height / 16)`, computed from the container (1.11).
* `[BS-DC]`: the end-of-frame code (1.4) takes the place of the Cr DC of a macroblock. A frame that carries it before all macroblocks were read is an error (message with the frame number and the macroblock count read).
* **Engine choice**: decoding stops when the last macroblock was read. The end-of-frame code after it is optional, and any bits after the last macroblock (the encoder pads the data) are ignored.

### 1.7 Dequantisation (words to coefficients)

`[M: rl_decode_block]`, `[M: quantisation tables]`. For one block, with `q` the scale of the DC word (bits 15..10):

1. All 64 coefficients start at 0 and the position `k` starts at 0.
2. **DC**: `value = s10(dc) * qt[0]`.
3. **AC**: each next word advances `k` by `run + 1` (`run` = bits 15..10). The end-of-block word `FE00` is tested first (step 7). Any other word that moves `k` past 63 finishes the block; if its level is non-zero it is an error (engine choice, 1.5), if its level is 0 it is ignored. Otherwise `value = (s10(level) * qt[k] * q + 4) >> 3`.
   **Engine choice**: psx-spx writes `/ 8` and does not say how negative numbers round; the engine floors (arithmetic shift), which is deterministic and needs no branch.
4. **Scale 0.** If `q = 0` the quantisation table is not used: every value, DC included, is `s10(word) * 2`, and it is stored at position `k` itself with **no zig-zag**. `[M: rl_decode_block]` states this and marks the DC formula as uncertain; the engine follows the written order (the scale-0 rule overrides the DC formula).
5. **Saturation.** Every value is clamped to -0x400..+0x3FF (signed 11 bits), DC included.
6. **Zig-zag.** When `q > 0` the value is stored at raster position `zagzig[k]` of the 8x8 block (row-major, `index = row * 8 + column`).
7. The end-of-block word (`FE00`) finishes the block; remaining coefficients stay 0. `[M: data input format]`: an `FE00` at the very start of a block, or right after an end-of-block, is padding and is ignored. This padding rule applies to raw run-length input only: words produced by the bitstream decoder of 1.5 are never treated as padding, so a DC word that happens to equal `FE00` is a DC.

**Quantisation matrix.** The matrix is not part of the BS data: the hardware gets it from a separate command, and psx-spx gives only the start and the end of the default table (`[BS-H: BS fraquant]`: "The decoder is using the default_quant_table (02h,10h,10h,13h,..,53h)"; the same sub-section says that header quant values 0001h..0003h "should give same results as for normal BS decoding", which ties normal decoding to that table). It also says that a luminance table of 64 unsigned bytes is used for Y1..Y4, that an optional second table is used for Cr and Cb, and that entry `qt[k]` is the one the formula above uses for scan position `k`). **Engine decision**: one matrix for all six blocks. Entry 0 is 2, as psx-spx lists it (the MPEG-1 value 8 would clip most of the DC range and contradict the scale-0 rule `s10 * 2`). Entries 1..63 are the default intra quantiser matrix of MPEG-1 (ISO/IEC 11172-2, "default intra quantizer matrix"), kept because they agree with the three other entries psx-spx lists (10h, 10h, 13h in scan order, and 53h = 83 last); entries 4..62 are not given by psx-spx. The table is indexed in scan order `k`:

```text
 2 16 19 22 26 27 29 34
16 16 22 24 27 29 34 37
19 22 26 27 29 34 34 38
22 22 26 27 29 34 37 40
22 26 27 29 32 35 40 48
26 27 29 32 35 40 48 58
26 27 29 34 38 46 56 69
27 29 35 38 46 56 69 83
```

This table is written in raster order (the usual way to print it) and `qt[k]` is the entry at raster position `zagzig[k]`, because the scan index `k` is what the formula uses.

**Zig-zag.** `[M: zig-zag tables]` gives `zigzag[raster] = scan index`. The inverse `zagzig[scan index] = raster`, derived from it, is:

```text
 0  1  8 16  9  2  3 10
17 24 32 25 18 11  4  5
12 19 26 33 40 48 41 34
27 20 13  6  7 14 21 28
35 42 49 56 57 50 43 36
29 22 15 23 30 37 44 51
58 59 52 45 38 31 39 46
53 60 61 54 47 55 62 63
```

(read left to right, top to bottom: scan index 0, 1, 2, ... 63.)

### 1.8 Block coefficient layout

The block handed to the IDCT is `blk[row * 8 + column]`, `row` = vertical frequency, `column` = horizontal frequency.

### 1.9 Inverse transform

`[M: IDCT]`. The hardware multiplies by a 64-entry table of 16-bit signed numbers with a 14-bit fraction and uses only the top 13 bits of each. psx-spx describes a direct matrix algorithm (two passes) and says its rounding is approximate and that the hardware may round at other places.

**Scale table** `S[64]`, signed 16 bits, as given for the standard table (hex, row by row):

```text
5A82 5A82 5A82 5A82 5A82 5A82 5A82 5A82
7D8A 6A6D 471C 18F8 E707 B8E3 9592 8275
7641 30FB CF04 89BE 89BE CF04 30FB 7641
6A6D E707 8275 B8E3 471C 7D8A 18F8 9592
5A82 A57D A57D 5A82 5A82 A57D A57D 5A82
471C 8275 18F8 6A6D 9592 E707 7D8A B8E3
30FB 89BE 7641 CF04 CF04 7641 89BE 30FB
18F8 B8E3 6A6D 8275 7D8A 9592 471C E707
```

The positive entries are `s0..s7 = 5A82, 7D8A, 7641, 6A6D, 5A82, 471C, 30FB, 18F8`; a negative entry is the bitwise complement of the matching positive one (for example `E707` is the complement of `18F8`), not its negation.

**Engine choice, integer algorithm.** Let `T[i] = S[i] >> 3` (arithmetic shift of the signed 16-bit value, i.e. the top 13 bits). One pass transforms a source array `src` into `dst`, for `y` and `x` in 0..7:

```text
sum        = sum over z = 0..7 of  src[y + z*8] * T[x + z*8]
dst[x + y*8] = (sum + 0x0FFF) >> 13
```

Two passes are run: the first from the coefficient block to a temporary block, the second from the temporary block to the output block. The first pass writes its result transposed (`dst[x + y*8]` with `y` taken from the source column), and the second pass transposes it back, so the output is in raster order (`out[row * 8 + column]`, the pixel row being vertical). The `+0x0FFF` is psx-spx's constant (it marks it as "or so"); the shift floors.

* No clamp between passes or after the second pass (psx-spx mentions none). All intermediate values fit in 32 bits: the dequantised inputs are within -1024..1023 and the largest `|T|` is 4018, so a first-pass sum is at most 8 * 1024 * 4018 (about 3.3e7), a first-pass result at most about 4016, a second-pass sum at most about 1.3e8 and a second-pass result at most about 15 800.
* An implementation may skip work for zero coefficients, as long as the output is bit-identical to the formula above.

### 1.10 Colour conversion

`[M: macroblock layout, yuv_to_rgb]`. A macroblock has the blocks Cr, Cb, Y1 (top left 8x8), Y2 (top right), Y3 (bottom left), Y4 (bottom right), already through the IDCT as signed values. Each chroma sample covers 2x2 pixels (nearest-neighbour up-sampling): for the pixel at `(px, py)` in the 16x16 macroblock, the chroma sample index is `(px / 2) + (py / 2) * 8`, and the luma value is the sample `(px % 8) + (py % 8) * 8` of the Y block that covers it.

psx-spx gives the real-number formulas `R = Y + 1.402 * Cr`, `G = Y - 0.3437 * Cb - 0.7143 * Cr`, `B = Y + 1.772 * Cb`, clamps each channel to -128..127, and adds 128 for the unsigned output (it writes this as an XOR with 0x80). It says that the fixed-point resolution of the hardware is unknown and that a 9-bit intermediate limit probably exists.

**Engine choice**, fixed point with 16 fractional bits (each constant is the real constant times 65536, rounded to the nearest integer):

```text
r = y + ((  91881 * cr                  + 32768) >> 16)
g = y + (( -22525 * cb -  46812 * cr    + 32768) >> 16)
b = y + (( 116130 * cb                  + 32768) >> 16)
channel = clamp(channel, -128, 127) + 128
```

Rounding is half up (the added 32768 then a flooring shift). `y`, `cb`, `cr` are the unclamped IDCT outputs; no 9-bit limit is applied before the formula. With the bounds of 1.9 (outputs within about +-15 800) the products stay inside 32 bits (the largest is `116130 * 15 800`, about 1.84e9). The result is RGBA with alpha 255 (the output is always 24-bit colour).

Monochrome macroblocks (`y_to_mono`) and the 15-bit output are not used.

### 1.11 Macroblock order and cropping

* A picture of `width x height` displayed pixels has `mbColumns = ceil(width / 16)` macroblock columns and `mbRows = ceil(height / 16)` macroblock rows. Macroblocks are 16x16 pixels.
* `[M: macroblock layout]` states that native data is usually arranged vertically (strips 16 pixels wide). **Engine decision**: the macroblocks of a frame are stored column by column: macroblock number `i` (0-based, in stream order) is at column `i / mbRows` and row `i % mbRows`, its top left pixel at `(16 * column, 16 * row)`. The left-most column comes first and each column is read from top to bottom.
* **Cropping** (psx-spx, section "STR Resolution": the decoding buffer is rounded up to multiples of 16 pixels and the picture is cropped to the given width and height): the decoded area is `16 * mbColumns` by `16 * mbRows`, anchored at the top left; pixels with `x >= width` or `y >= height` are decoded and discarded. **Engine choice**: the top-left anchoring and the output layout below. The output buffer is `width * height * 4` bytes, RGBA, rows top to bottom, no row padding.

### 1.12 Choices a reference could contradict

These engine choices change the decoded picture if they differ from what a real encoder and player used. They are the points to check first when a decoded frame is compared with a reference player; changing one is a change of this specification, of the tests that prove it, and of the ADR.

1. **Quantisation matrix** (1.7): entry 0 is 2 (psx-spx), entries 1..63 are those of the MPEG-1 default intra matrix (entries 4..62 are not given by psx-spx). The `.mdecvideo` container has no field for a matrix, so a picture encoded for another matrix needs a container change.
2. **Macroblock order** (1.11): column by column.
3. **Negative magnitudes of the version 3 DC** (1.4): `n = 0` is the largest magnitude.
4. **IDCT and colour rounding** (1.9, 1.10): psx-spx says the hardware is not reproduced bit for bit; the engine's formulas are exact and documented, so the output may differ from the hardware by small rounding differences.
5. **DC when the scale is 0** (1.7): `s10 * 2`, as written by psx-spx, which marks the DC formula as uncertain.

## 2. Container

A `.mdecvideo` file (asset type `mdecvideo`, extension `.mdecvideo`) is little-endian. `MdecVideoAsset.Load` reads the header and the offset table only; frames are read on demand by the player. Every invalid field throws an `InvalidDataException` that names the file and the field.

| Offset | Size | Field | Rule |
|---|---|---|---|
| 0 | 4 | Magic | `MDVC`. |
| 4 | `u16` | Format version | 1. |
| 6 | `u16` | Flags | Reserved, must be 0. |
| 8 | `u16` | Width | Displayed width, 1 to 4096. |
| 10 | `u16` | Height | Displayed height, 1 to 4096. |
| 12 | `u32` | Frame count | At least 1. |
| 16 | `u32` | Frame rate numerator | Non-zero. |
| 20 | `u32` | Frame rate denominator | Non-zero. Frames per second = numerator / denominator. |
| 24 | `u32` | Audio offset | From the start of the file. |
| 28 | `u32` | Audio length | `(0, 0)` when there is no audio. An offset with a length of 0 is refused. |
| 32 | `u32` x (frame count + 1) | Offset table | From the start of the file, strictly increasing. Frame `i` runs from offset `i` to offset `i + 1`. Offset 0 must not point inside the header or the table, and the last offset must not exceed the file. |

Each frame is a BS frame as described in section 1.2. The audio section is a complete WAV file (16 bit PCM, mono or stereo, 8000 to 48000 Hz: the range every audio backend streams, [ADR-0162](../decisions/0162-a-video-plays-its-wav-audio-section-and-paces-its-frames-on-the-played-position.md)). Besides lying inside the file and starting at or after the end of the last frame, it is read at load for its header: a section that is not a readable WAV, is not 16 bit PCM, has more than 2 channels or a rate outside the range fails the load with an `InvalidDataException` that names the file and `audio section`. No rate is assumed or corrected. The load exposes `AudioSampleRate`, `AudioChannelCount`, `AudioFrameCount` and `AudioDuration` (0 without audio). The WAV is read in place through `BoundedReadStream`, a read-only view on a byte range, so nothing is copied. The player plays it (section 3.1).

Tests: `CasaEngine.Tests/Video/MdecVideoAssetTests.cs`.

## 3. Player

`MdecVideoPlayer` (namespace `CasaEngine.Framework.Video`) implements MGUI's `IUIVideo`.

* It owns one `Texture2D` of the displayed size (`SurfaceFormat.Color`), the same instance for its whole life, and disposes it with itself. `CurrentImage` exposes it, `CurrentSourceRect` is always null.
* It opens the container file once, with a `FileStream` kept open until `Dispose`, and reads each frame into one buffer sized by the longest frame.
* It decodes on the calling thread (the game thread) into one reused RGBA buffer, then makes one `SetData` per newly shown frame. Nothing is allocated after the constructor.
* Frame 0 is decoded by the constructor.
* Clock: the time given to `Advance` is summed in integer ticks. Frame `k` is shown while the elapsed time is within `[k, k + 1)` frame periods (a period is `denominator / numerator` seconds, computed without rounding the period). A frame that is late is not decoded: only the frame due now is. `Advance` with a zero or negative time does nothing.
* End: when the elapsed time covers every frame, the last frame is shown (decoded first if a late jump skipped it), `IsEnded` becomes true, and the last frame stays displayed.
* `Restart` goes back to frame 0 and clears `IsEnded`.
* A frame that cannot be read or decoded (`InvalidDataException` or `IOException`) ends the video, and one error is logged for the player, naming the file and the frame.
* A player is created per element by `CasaUIAssetProvider.TryCreateVideo(name, out IUIVideo)`: `name` is an asset id or a catalogue name of an asset of type `mdecvideo`. The container header is loaded once per name and shared by the players of that name. An unknown name, an asset of another type, a load failure or a missing graphics device returns false and logs one warning per name. A disposed provider creates nothing and returns false, without a warning.

Tests: `CasaEngine.Tests/Video/` (bitstream, frame decoder and container tests on synthetic frames with exact expected output).

### 3.1 Sound

A container with an audio section is played by the player when it is given an `AudioService`. Decision: [ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md), which replaces ADR-0162 and ADR-0264. Constructor: `MdecVideoPlayer(GraphicsDevice, MdecVideoAsset, Action<MdecVideoPlayer> disposed = null, AudioService audio = null, string soundBus = null, object soundOwner = null)`; a null service makes a silent player, and `IUIVideo` is unchanged.

* **Set-up.** The WAV of the section is checked when the asset is loaded (section 2). The constructor opens the section with its own `FileStream` through `BoundedReadStream` and `WavStreamReader`, creates one streaming voice (`AudioService.PlayStream`) on the bus given (`Music` when it is null or empty) at the volume set (1 by default), with the owner given (the player itself when it is null), and queues about one second of track in buffers of about 20 ms. The voice is not started. The sound is never looped and the format has no start offset.
* **Start.** The first `Advance` of positive time starts the voice, so a host that creates a player and does not advance it yet is silent.
* **Clock.** While the voice is alive, `Advance` tops the queue up and sets the elapsed time from the played position divided by the sample rate, never backwards: the exact count of the backend when it has one (`AudioService.TryGetPlayedFrames`, the software backend, see [audio-system.md](audio-system.md)), else the count of whole buffers played (`AudioService.GetStreamPlayedFrames`, the MonoGame backend, by steps of about 20 ms). The time given to `Advance` is ignored for as long as the sound paces the video, so a late frame is skipped to catch the sound, and a stalled or paused voice holds the picture.
* **Fallback.** The summed time of the section above is used, continued from the last position, when the asset has no audio, when no `AudioService` is given, when the backend does not stream (the null backend) or refuses the voice, when the voice is gone (stopped by `StopSound` or by something else), and after the track has been played to its end.
* **End.** The video ends at its last frame. A track longer than the video is cut: the voice is stopped with the video. A shorter track ends first and the summed time finishes the video. Fading out the end of a longer sound belongs to the game.
* **Release.** The voice is stopped by `Dispose`, `StopSound` (the picture stays where it is and goes on silent if `Advance` is called again), `Restart` (which then creates the track again, started by the next `Advance` of positive time), the end of the video, a frame read failure and a track read failure (the sound ends, the video goes on). No voice outlives its player. A track that cannot be opened is logged as an error, the video plays silent and `Restart` does not try it again.
* **Members.** `HasSound` (a voice could be created; stays true after the sound ended or was stopped), `IsSoundClock` (the voice is alive), `IsPlayingAudio` (the player holds a voice), `SoundVolume` (get and set, clamped, applied before the bus gain), `FadeSoundVolume(target, seconds)`, `StopSound()`, `PauseSound()` and `ResumeSound()`. The volume and the target of a fade are kept for the sound of a `Restart`.
* **Pause.** Pausing the sound pauses the picture, because the played count stands still. A sound paused before its first start stays unstarted until `ResumeSound`.
* **Hosts.** `VideoSpriteComponent` takes the service of the game (`AudioSystemComponent`), plays on its `sound_bus` field (section 9.1) and gives its world as the owner, so that clearing the world stops the sound. `Stop()` stops the sound for good; a world paused by its time scale (an update of zero time) pauses the sound and the next positive time resumes it; a disable stops it (section 9.6). The `Video` element takes the service from `CasaUIAssetProvider.AudioService`, which `UIRoot` sets from the game (`CasaMonoGameBackendOptions.AudioService` for another host), plays on `Music` and gives the provider as the owner. Both dispose their players, which stops the voice.
* **Cost.** No allocation in `Advance` nor in the feed: one buffer sized once and one ring of positions per voice entry. The track is read on the game thread, about 20 ms of data per buffer.

Granularity and limits of the position. The exact count leads the audible position by about two frames of the sound (0.1 ms at 22 050 Hz) and ignores the latency of the output device; neither is compensated. The count of whole buffers moves by about 20 ms for a video voice, a buffer counting as played once the backend no longer reports it pending; on MonoGame the backend's own latency adds. That count is wrong by one buffer if the backend drops one (it logs it). At most 255 buffers may be queued per voice, the player keeps 50. A backend that always reports no pending buffer (a test double) makes that count equal to what was submitted.

Tests: `CasaEngine.Tests/Video/MdecVideoPlayerTests.cs` (fake backend counting buffers: start, image follows the simulated position, longer and shorter tracks, restart, dispose, a stopped voice, no streaming backend, silent video), `CasaEngine.Tests/Video/MdecVideoPlayerSoundGpuTests.cs` (the exact count, the fallbacks, the end, `Restart`, `Dispose`, the volume and the fade, the pause, the allocation), `CasaEngine.Tests/Video/VideoHostSoundGpuTests.cs` (the hosts) and `CasaEngine.Tests/Audio/AudioServiceStreamPositionTests.cs`.

**Not verified by a test:** that the picture and the sound are aligned when heard on a real device. This needs a listening and looking check: the runnable project `Projects/VideoAudioSample` (a beep and a flash at the start of each second) is made for it.

## 4. The `Video` element

In a data-driven screen's XAML, `<Video SourceName="clip" />` creates an `MGVideo` (a subclass of `MGImage`, so it stretches and filters like an image). It asks the host for the video through `IUIAssetProvider.TryCreateVideo`; MGUI itself knows nothing about MDEC. See [Data-driven screens](data-driven-screens.md#video-element-and-playvideo) for the attributes.

* The element advances the video in its `UpdateSelf` by the elapsed time of the frame, so a collapsed element does not advance it.
* When the video reaches its end by playing, it raises `Ended` once and runs the command named by `EndedCommandName`. A video that is skipped does not raise `Ended`.
* `Skip()` raises `Skipped` once and runs `SkippedCommandName`. It works only when `IsSkippable` is true and the video is playing (resolved, not ended, not skipped); otherwise it returns false. A skipped video stops advancing and keeps the frame it was on.
* If the host cannot resolve the source, nothing is shown and nothing plays (`IsPlaying` is false).
* The video is disposed when `SourceName` changes and when the element is disposed. `MGImage.Source` is stored but ignored: setting it neither replaces nor restarts the video.
* A data-driven screen disposes the videos it holds with itself, when it is hidden or disposed and when it fails to load (a screen whose XAML fails to load disposes the videos its elements had already created, even though it never reaches a stack; this needs the engine's own `CasaUIAssetProvider`, which records the videos created during the load, and a host provider of another kind leaves them to be released with itself), so the texture and the open file of each player are released with the screen. An element removed from another tree is not disposed by MGUI (section 7).
* A disposed player keeps `IsEnded` as it was, ignores `Advance` and `Restart`, and returns a null `CurrentImage`: an element that still holds it raises no `Ended` and draws nothing.
* **Sound** ([ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md)). `CasaUIAssetProvider` gives each player its audio service (`CasaMonoGameBackendOptions.AudioService`, filled by `UIRoot` with `game.AudioSystemComponent?.Service` when the view is created), the `Music` bus (the XAML of `Video` has no bus) and itself as the owner of the voice. With no service, the player is silent, with no error. A game sets the volume or a fade of the sound of an element through `MGVideo.Video` (a read-only accessor, MGUI's ADR-0040): `(mgVideo.Video as MdecVideoPlayer)?.FadeSoundVolume(0.2f, 1f)`. The element owns the video and replaces it when the source changes, so read the property each time and neither cache nor dispose it.

## 5. Skipping

A video with `IsSkippable="True"` is skipped by a Submit or a Cancel press of the project's UI input mapping ([ADR-0080](../decisions/0080-data-driven-navigation-through-a-ui-input-mapping.md) path, changed by ADR-0128).

* `UINavigationInput` calls its `SubmitOrCancelPressed` hook for each Submit or Cancel press (phase Pressed, never a repeat), before the MGUI desktop sees the action.
* `UIRoot` answers by asking the screen at the top of the stack, when it is a `DataDrivenScreen`, to skip its playing skippable videos.
* When at least one video was skipped, the press is consumed: the desktop does not get it, so no focused button is clicked and no `cancel_command` runs. Otherwise nothing changes: Submit goes to the focused button and an unhandled Cancel goes to the `cancel_command`.
* `DataDrivenScreen.SkipVideos` stops the sound of the player of each video that `Skip()` skipped, through `MGVideo.Video`, as MGUI's ADR-0039 asks of the host; `Dispose` of the screen stops the sound of every video it holds before it disposes the element.
* Only the screen at the top is concerned. Without a `UIInputMapping`, no key skips a video; `MGVideo.Skip()` can still be called by code.

Tests: `CasaEngine.Tests/UI/DataDrivenScreenVideoTests.cs`.

## 6. The `PlayVideo` cut-scene action

`{"type": "PlayVideo", "target": "<screen id or name>"}`. It opens the screen the way `OpenScreen` does (same failures, same rule under external view management, where nothing opens and the action ends at once), waits until every `Video` of the screen has ended or been skipped, then removes the screen.

* A screen that has no `Video` element fails the play.
* A `Video` whose source the game could not resolve is not playing, so it does not hold the action back.
* If the screen leaves its view's stack by another path while a video still plays (a `close_screen` action, a pop), the wait ends and the action completes.
* The action removes the screen, which hides it and disposes its videos.
* If the cut-scene is stopped before the end, the screen is removed anyway. When the world is cleared the views go with it and there is nothing to remove.

Tests: `CasaEngine.Tests/Cutscenes/PlayVideoCutsceneActionTests.cs`. A runnable project: `Projects/VideoSample`.

## 7. Limits

* **Sound** (section 3.1): WAV, 16 bit PCM, mono or stereo, 8000 to 48000 Hz; no start offset between picture and sound, no decoder for another format. The sound follows the playback, so it stops with a skip or a dispose. It was not heard on a real device.
* **Paused host:** a host that stops calling Advance does not pause the voice; the sound goes on and the picture catches up when Advance is called again. `VideoSpriteComponent` pauses it itself while its world's time scale is zero.
* **The exact clock is the software audio backend's**, the default. On the MonoGame backend the picture follows the sound by steps of one buffer (about 20 ms). Without an audio service or device the video is silent.
* **Sound formats.** The audio section is read as a WAV of 16-bit PCM, mono or stereo. A WAV of another format (not 16-bit PCM, more than 2 channels, a rate outside 8000 to 48000 Hz, or not a readable WAV) fails the load of the asset with an `InvalidDataException` that names the file and `audio section` (section 2). Only the audio section of the container is played; interleaved XA audio is not.
* **Frozen device.** If the audio device stops consuming while the voice exists, the played count stands still and so does the picture. No watchdog falls back to the time of `Advance` after a stall.
* **Audible position.** The position leads the audible sound by about two frames of the sound (exact count) or lags it by up to a buffer (whole buffers), and does not include the latency of the output device (22 to 32 ms measured on the software backend, see [audio-system.md](audio-system.md)).
* **No interleaved streams.** Only the `.mdecvideo` container is read; interleaved STR streams and their XA audio are not.
* **24-bit colour only.** The output is RGBA with alpha 255; the 15-bit and monochrome macroblock outputs are not used.
* **One quantisation matrix, no field to change it** (sections 1.7 and 1.12): a picture encoded for another matrix needs a container change.
* **Not bit-exact with the console.** psx-spx says the hardware arithmetic is not reproduced bit for bit; the engine's formulas are its own (sections 1.9 and 1.10).
* **Decoding runs on the game thread.** Section 8 gives the cost. A late frame is skipped, not decoded.
* **Encrypted and other BS header variants** are refused (section 1.2).
* **Collapsed element:** it does not advance, like an animated image. A `Video` that is collapsed or has no visible area (zero size, or fully clipped by its parent or the view) and is not skippable never ends, and a `PlayVideo` on its screen keeps waiting; nothing times the wait out. Its sound, if it started, goes on until the video is released.
* **Outside data-driven screens:** MGUI does not dispose an `MGVideo` that is removed from a tree; the host calls `Dispose` on it.
* **No skip while the navigation is suspended:** a screen whose command waits for a fade ignores the presses of Submit and Cancel meanwhile.
* **Editor:** the asset has no editor.
* **Review defects.** See [the review](../audits/retrodoc-review-video-guide.md): D1, the 32-byte header is read with one `Stream.Read`, so a stream that returns it in two parts is refused as too short; D2, the `u32` frame count, frame lengths and the total duration are converted to `int` or `long` without a bound (the cases need multi-gigabyte files or an absurd duration; a negative end time ends the video at the first positive `Advance`); D4, `InitializeWithWorld` sets `IsVisible` to false and the editor save writes `is_visible: false` for an invisible entity, whether the edited world goes through that path was not observed; X1, `VideoSpriteComponent.CreatePlayer` and `CasaUIAssetProvider.TryCreateVideo` repeat the same resolution with different failure policies.
* **Child components of the world video component are not drawn:** `VideoSpriteComponent.Draw` does not call `base.Draw`. See [the review of the world and entities](../audits/retrodoc-review-world-and-entities.md) (D10).
* **Not compared again:** the psx-spx statements quoted in section 1 were not compared again with psx-spx during the verification of this page.

## 8. Measure

The decoding of a synthetic 320x224 frame, in frames per second, in Release, compared with 4 times the rate of a 30 frames per second video (120 frames per second, the threshold used below).

What is measured: `MdecBitstreamDecoder.Decode` followed by `MdecFrameDecoder.Decode` on one frame, in a loop on one thread, into reused buffers. The file read and the texture `SetData` are not included (the first is a small read of one frame, the second needs a graphics device).

The frames are synthetic version 2 frames of 20 x 14 macroblocks, written by the test encoder (`CasaEngine.Tests/Video/MdecTestEncoder.cs`) with small AC levels and the same number of AC codes in each of the six blocks of every macroblock. The AC density sets the frame size, so the figure is given for several densities.

Machine and configuration: AMD Ryzen 9 9900X (12 cores, 24 logical processors), Windows 11 (10.0.26300), `CasaEngine.dll` built in Release (target `net9.0-windows`), run by a console program on the .NET 10.0.14 runtime, workstation garbage collector, one thread. Method: 300 warm-up decodes, then 5 runs of 2 seconds each; the table gives the minimum, median and maximum of the 5 runs. The program was a throwaway console program outside the repository.

> **Unverified:** the figures of this section come from that program, which is not in the repository; they cannot be reproduced from the code. `CasaEngine.Tests/Video/MdecTestEncoder.cs` only builds the synthetic frames. Open question for the author: add the measuring program to the repository (a benchmark or a test), or accept the figures as a dated note. They were not measured again for this verification.

| AC codes per block | Frame size (bytes) | Frames per second (min / median / max) |
|---|---|---|
| 0 (DC only) | 2 530 | 1656 / 1673 / 1685 |
| 4 | 9 586 | 1290 / 1292 / 1294 |
| 10 | 20 170 | 1076 / 1077 / 1082 |
| 20 | 37 810 | 816 / 820 / 823 |

The slowest case measured, 816 frames per second, is 6.8 times the 120 frames per second threshold. At 30 frames per second a frame lasts 33.3 ms, and this decode takes about 1.2 ms at the slowest density measured. The figure holds for this machine only, and the frames are synthetic: it is not a measure of any particular video content.

## 9. The world video component

[ADR-0130](../decisions/0130-a-world-video-component-and-an-any-key-input.md). `PlayVideo` (section 6) shows a film in an MGUI screen, which is drawn after the scene and so covers every sprite of the world. `VideoSpriteComponent` draws a film as a sprite of the world instead, so sprites can be drawn over it. The working example is `Projects/VideoSpriteSample`.

### 9.1 Component and JSON

`VideoSpriteComponent` is a scene component, usually the root component of an entity of a `.world`.

| Key | Type | Default | Meaning |
|---|---|---|---|
| `video` | string | required | Name or id of a catalogued `mdecvideo` asset. |
| `color` | object `{"r", "g", "b", "a"}` | white | Tint passed to the renderer as is. Four integer keys from 0 to 255 (the object format of the entities, not the array of cut-scene actions). |
| `draw_order` | integer | `0` | Order of the film among sprites of equal Z (section 9.3). A JSON integer; any other shape fails the load. |
| `sound_bus` | string | `Music` | Name of the audio bus that plays the sound of the container (section 3.1). A non-blank string; the name is not checked against the project mixer. Ignored by a container without sound. |
| `placement` | string | `sprite` | `sprite` draws a sprite of the world (this section); `view_background` draws the film behind the 3D view (section 9.6). Any other value fails the load. |

```json
{
  "name": "clip",
  "root_component": {
    "name": "VideoSpriteComponent",
    "type": "VideoSpriteComponent",
    "coordinates": { "position": { "x": 0, "y": 0, "z": 1 }, "scale": { "x": 1.5, "y": 1.5, "z": 1 }, "rotation": { "x": 0, "y": 0, "z": 0, "w": 1 } },
    "children_component": [],
    "video": "clip"
  }
}
```

The excerpt shows the component keys only; a loadable entity node also needs the keys listed in [static-sprite-component.md](static-sprite-component.md#json).

* A missing, blank or non-string `video`, a `color` that is not an object with the four integer keys in 0..255, a `draw_order` that is not a JSON integer of the `int` range, a `sound_bus` that is not a non-blank string, or a `placement` that is not `sprite` or `view_background`, fails the load with an `InvalidDataException` naming the component, the field and the value.
* `Load` only keeps the name. The asset is resolved in `InitializeWithWorld`, once the world is known.
* **The entity is hidden at load.** `InitializeWithWorld` sets `Entity.IsVisible` to false whatever `is_visible` says. Only a cut-scene action shows it (section 9.4).
* The copy constructor carries the name, the colour and `placement`; each clone creates its own player and asset handle.
* `Detach` and `Dispose` release the player and the asset handle. The editor save path writes `video`, `color` only when it is not white, `draw_order` only when it is not 0, `sound_bus` only when it is not `Music`, and `placement` only when it is not `sprite`. The copy constructor also carries `draw_order` and `sound_bus`.
* The component applies the `Scale` of its transform. Its bounding box is the size of the picture around the position, so the world frustum does not cut the film.

### 9.2 Creation failures

All of them happen in `InitializeWithWorld`. The component releases whatever it had acquired (player, asset handle) before it throws, which stays correct whatever the loader does next (the world rolls an entity that failed back and detaches its components, ADR-0251, and `Detach` releases the same things idempotently), then throws an `InvalidDataException` that names the component, the field `video` and the value, with the original exception as inner exception when there is one. The causes:

1. the name or id is not in the asset catalogue (a blank name is the same failure);
2. the catalogued asset is not of type `mdecvideo`;
3. the asset cannot be acquired;
4. the `MdecVideoPlayer` constructor throws (file missing or unreadable, texture creation failure, or an asset content manager without a graphics device);
5. picture 0 cannot be decoded. The constructor does not throw in that case: it ends the player and logs once (section 3). The component detects an ended player right after construction and treats it as a failure.

What happens next depends on the path that initialised the entity:

| Path | Outcome |
|---|---|
| Loading a `.world` (`World.InternalAddEntities`) | The exception is logged and the entity is not added. It is absent from the world, and a `PlayVideoSprite` on its name fails like an unknown entity. |
| Adding an entity reference or a child entity, or adding a component to an entity afterwards | The exception reaches the caller. |

### 9.3 Playback, draw and depth rule

* `Play()` puts the film back on picture 0 and starts it; `Stop()` stops it where it is; `IsPlaying` and `IsEnded` report the state. `Play()` on a component without a player throws `InvalidOperationException`.
* `Play(bool hideWhenEnded)` ([ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md)) does the same, and with `true` the component hides its entity in the update where the film ends. `Play()` is `Play(false)`. Each play sets the flag again, and `Stop()` clears it.
* `Update` advances the player by the received time (the scaled game time, as for the sprite actions of ADR-0129), only while the film plays. At the end, the playback stops and the last picture stays drawn as long as the entity is visible; after `Play(true)` the entity is hidden in that same update, a picture that cannot be decoded included. `Update` and the draw do not allocate.
* **First picture shown.** `PlayVideoSprite` and `StartVideoSprite` start the film in the coroutine update, and the component's `Update` advances it in the same game frame, before the draw. The first picture drawn is therefore the one reached after the first game step: picture 0 is skipped when a game step is at least one film frame long (for example a 15 fps film under a game step of 1/15 s or more). At 60 updates per second, a 15 fps film shows picture 0.
* **Sound** ([ADR-0281](../decisions/0281-one-video-player-plays-the-sound-of-its-container.md)). The player is created at the initialisation of the world with the audio service of the game, `SoundBus` (`Music` when null or empty) and the world as the owner of the voice, so clearing the world stops the sound, as it does for sound emitters. The sound starts with the film, not at the load: the voice is created at the initialisation but started by the first `Update` after `Play()`. `Stop()` stops the sound for good. A scaled time of zero or less pauses the sound once, and the first positive time resumes it; `Play()` and the release reset that state. A game that has no audio service gets a silent film. While the sound is the clock, the time scale is not followed: a scale other than 0 or 1 changes nothing, because the picture follows the frames played and the sound plays at its own rate; only a zero time pauses both.
* **Draw.** The whole texture of the player is the source and its centre is the origin, so the position is the centre of the film. The Z is `Position.Z`. The call is a key-less `SpriteRendererComponent.DrawSprite(Texture2D, Rectangle, Point, Vector2, float, Vector2, Color, float z, SpriteEffects, bool ignoresDepth)` (an additive overload) with `ignoresDepth: true`. With a `draw_order` other than 0 it calls the overload that takes a final `int drawOrder`. Nothing is drawn while there is no player.
* **Depth rule.** Sprites without a sort key are ordered by Z and the larger Z is drawn first; the 2D camera sits at a larger Z than its target, so a larger Z is nearer but is drawn earlier. The film neither tests nor writes the depth buffer: a sprite of a smaller Z, drawn after it, blends over it instead of being rejected by the depth test. A film of a smaller Z than a sprite is drawn after that sprite and covers it.
* **With transparent meshes** ([ADR-0570](../decisions/0570-opaque-sprites-are-drawn-before-translucent-meshes.md)). A film ignores depth, so the transparent meshes are drawn before it and it covers them. The opaque sprites drawn before the film are also drawn before the transparent meshes; those drawn after it (a smaller Z) are drawn after the meshes and cover them. A translucent sprite drawn after the film is not sorted with the transparent meshes ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)). A film behind the scene uses the placement `view_background` (section 9.6), which has none of these limits. A particle effect in front of the film is drawn after it, unless a translucent object is nearer than the effect: the effect is then drawn before the film, which covers it ([ADR-0590](../decisions/0590-a-particle-effect-is-sorted-as-one-object-among-translucent-ones.md)).
* **Limit.** Only the film leaves the depth test. A blended static sprite without a sort key is translucent: it is drawn after the other sprites, the film included, even when the film is nearer, and it writes no depth ([ADR-0571](../decisions/0571-blended-sprites-and-translucent-meshes-share-one-order.md)). A blended sprite with a sort key and without `translucent` still writes depth. Overlapping blended sprites of one place follow `draw_order` (see below). See [static-sprite-component.md](static-sprite-component.md#draw-order-of-a-blended-sprite).
* **Draw order ([ADR-0131](../decisions/0131-sprites-of-equal-depth-follow-a-draw-order.md)).** At an equal Z, the entry with the smaller `draw_order` is drawn first, so the film (`draw_order` 0 by default) is covered by a sprite of the same Z with a larger `draw_order` and covers one with a smaller value. At an equal `draw_order`, the submission rank of the frame decides; it follows the places the entities hold in the world's spatial index ([ADR-0574](../decisions/0574-the-world-sorts-its-entities-in-a-flat-array-tested-with-simd.md)): a move does not change it, but data does not choose it, so overlapping entities of the same Z should be given different `draw_order` values. Entries with a sort key are not affected. See [static-sprite-component.md](static-sprite-component.md#draw-order-of-sprites-of-equal-depth).
* The film has no skip of its own. A cut-scene leaves it with `ExitOnInput`.

### 9.4 The `PlayVideoSprite` cut-scene action

`{"type": "PlayVideoSprite", "entity": "<name>"}`. The action:

1. finds the entity and checks that its root component is a `VideoSpriteComponent` with a player;
2. makes the entity visible and calls `Play()`;
3. waits until the film is no longer playing (its end);
4. hides the entity.

If the play stops before the end (stop, replacement by `ExitOnInput`, failure), the cleanup of the instruction stops the film and hides the entity, unless the component was already disposed or the entity removed from the world (the world is cleared). The cleanup of an interrupted play runs at the next update of the coroutine manager, so one game frame later.

It fails the play (`Failed`, the message names the entity) when the entity is unknown (also when its creation failed, section 9.2), when its root component is not a `VideoSpriteComponent`, or when the component has no player (its `InitializeWithWorld` did not complete). The validator refuses a missing or blank `entity`. Fields and timing are also in the [cut-scene doc](cutscene_commandes_sequentielles_async_coroutine.md#playvideosprite-adr-0130).

A runnable project: `Projects/VideoSpriteSample`.

### 9.5 The `StartVideoSprite` cut-scene action

[ADR-0132](../decisions/0132-a-world-video-can-run-to-its-end-after-its-cutscene.md). `{"type": "StartVideoSprite", "entity": "<name>"}`. The action:

1. checks the entity like `PlayVideoSprite` (section 9.4), with failure messages that begin with `StartVideoSprite:`;
2. makes the entity visible and calls `Play(hideWhenEnded: true)`;
3. ends in the same update, without waiting and without any cleanup.

The film then runs to its end whatever happens to the cut-scene: a stop, a replacement (`ExitOnInput` among them) or a failure of the play does not touch it, and only clearing the world stops it. The component hides the entity in the update where the film ends, so the last picture is drawn exactly its duration, one game frame less than with `PlayVideoSprite`, which sees the end at the next update. A later `StartVideoSprite`, for example at the next lap of a `Repeat`, starts the film again from picture 0. A `StartVideoSprite` on a film that a `PlayVideoSprite` waits for takes it over, and a `PlayVideoSprite` on a film started by `StartVideoSprite` owns it with its cleanup (both through `PlayGeneration`). Fields and timing are also in the [cut-scene doc](cutscene_commandes_sequentielles_async_coroutine.md#startvideosprite-adr-0132).

A runnable project: `Projects/VideoSpriteExitSample`.

### 9.6 Activity

[ADR-0257](../decisions/0257-components-register-in-onenable-and-ondisable.md). The playback follows the activity of the component (the entity and all its parents enabled, the entity in a world):

* When the component stops being active (`OnDisable`: the entity or a parent is disabled, the entity leaves the world) the film stops where it is and the component remembers whether it was playing, and with which `Play(hideWhenEnded)` rule.
* When it becomes active again (`OnEnable`) a film that was playing starts again from picture 0 with the same rule, as the same play (`PlayGeneration` does not change). A film that was not playing stays stopped. An entity that enters a world never plays by itself.
* `Stop()` called while the entity is disabled cancels the restart. Leaving the world and `Detach` do too, so entering again never resumes a film.
* The player and the asset hold are not released by a disable: they live from `InitializeWithWorld` to `Detach`.
* A disable also stops the sound of a video with an audio section (`MdecVideoPlayer.StopSound`), whether the film was playing or not; the `OnEnable` restart starts it again with the picture. `Stop()` does not stop the sound: its player is a paused host (section 7, "Paused host"), so what is already queued, about one second, plays out and the voice stays held until a restart, a disable or `Detach`.
* `PlayVideoSprite` waits for `IsPlaying`: when its entity is disabled the film stops, the action ends like at the end of the film and its cleanup hides the entity (unless the entity is enabled again before the coroutines run, in which case the play goes on). A `StartVideoSprite` film restarts on enable and still hides the entity at its end.

### 9.7 The film as the background of the 3D view

[ADR-0265](../decisions/0265-a-video-can-be-drawn-as-the-background-of-the-3d-view.md). With `"placement": "view_background"`, the component does not draw a sprite. The film is drawn behind everything else of the view, so meshes, sprites and particles are drawn over it. The camera that follows its pictures is the camera track ([camera-behaviour-components.md](camera-behaviour-components.md#cameratrackcomponent), ADR-0266).

* **Registration.** The component registers itself in its world in `OnEnable` and unregisters in `OnDisable` (the entity or a parent is disabled, the entity leaves the world, the edit world sleeps), at `Detach`, at `Dispose` and when the world is cleared (ADR-0257). The entity still starts hidden (section 9.1), and `PlayVideoSprite` and `StartVideoSprite` show it as usual.
* **Submission.** At the start of each `World.Draw`, once per view, the world submits the first registered background whose entity is visible in the hierarchy (itself and its parents, ADR-0256) and which has a picture. The `ViewBackgroundRendererComponent`, the first renderer flushed, draws it at its flush of that view and forgets it. A paused film (`TimeScale` 0) keeps its last picture on screen, and the background does not go through the frustum query, so it stays visible wherever the camera looks.
* **Views.** A view shows the background of its own world: two views of one world both show it, a view of another world, such as the editor previews, shows none.
* **Fit.** The picture is fitted to the viewport without distortion; a different aspect ratio leaves black bars. The position, scale and z of the entity play no part.
* **State.** The quad is drawn with an opaque blend and without testing or writing the depth, and the previous blend, depth, rasterizer and sampler states are restored. In the linear colour path the shader decodes the display colours, as for the sprite film, with no copy of the texture.
* **Sky.** For a view that received a background, the sky of the environment is not drawn, because it would cover the film; the environment lighting is unchanged. The default clear colour mode is not concerned.
* **Limits.** One background per view (the first visible one registered); no depth written, so nothing of the scene is hidden by it and it is never in front of anything.
* **Picture notice.** `CurrentFrameIndex` (0 is the first picture, -1 without a player) is public, and `FrameChanged(int)` is raised in `Update` when the picture changes and by each `Play()` once the film is back on its first picture, so a subscriber sees the picture of the frame being drawn. `PositionSeconds` (public, 0 without a player) is the played time of the film between its pictures, the clock that chooses the picture (paced by the sound when it plays); a linear or Hermite camera track follows it (ADR-0350 D7). A step camera track takes the key of the time of the picture shown, picture i at i × denominator / numerator of the video (`FrameTimeSeconds`, internal, computed as the time of a key), not the key of its index: a track keyed at the rate of the film shows key i with picture i, and a track of another rate follows time ([ADR-0393](../decisions/0393-camera-track-keys-are-seconds.md)).
