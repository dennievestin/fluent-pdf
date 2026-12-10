# Architecture

FluentPdf turns a description of a document into a PDF file in three steps, each in its own layer:

```
Builders  ──build──▶  Blocks  ──paginate──▶  Fragments per page  ──render──▶  PDF bytes
(public API)          (Layout/)              (Layout/Paginator)                (Rendering/, Pdf/)
```

## 1. Builders: the public API

`PdfDocument`, `ContentBuilder`, `ColumnsBuilder`, `TableBuilder` and the other builders only collect
what the user asked for. Their callbacks run when the document is saved, so the order of the calls
in the chain does not matter. Each builder produces a tree of **blocks**. Text styles are resolved
at this point, so every block holds a concrete `TextStyle`.

## 2. Layout: "place what fits, return the rest"

Every block implements a single method:

```csharp
LayoutResult Layout(LayoutArea area);   // area = available width, height, and "is this the top of a page?"
```

It returns one of three results:

- **Complete**: the whole block fit. The result holds a `Fragment`, which has a known height and a draw callback.
- **Partial**: part of the block fit. The result holds a fragment plus a *remainder block* that continues on the next page.
- **NothingFits**: nothing could be placed here. The paginator tries the whole block again on the next page.

The splittable blocks build on this contract:

| Block | How it splits |
| --- | --- |
| `TextBlock` | By line. The remainder keeps the lines that have already been wrapped. |
| `StackBlock` | Places children until one doesn't fit. The remainder is that child's remainder plus the rest. |
| `ColumnsBlock` | Lays out every column at once. Each column continues independently. |
| `TableBlock` | By row. It repeats the header, never splits a row unless it is taller than a page, and never leaves a header alone. |

**Infinite-loop guard.** When `IsTopOfPage` is true, a block *must* place something, because a new
page would not give it more room. Text then places at least one line, images shrink and tables
split their first row. The paginator also enforces a maximum page count as a safety net.

**No blank pages.** A fragment knows whether it draws anything (`Fragment.IsBlank`: spacing, empty
text, empty columns). When only blank content sits at the top of a page and the next block does not
fit below it, `StackBlock` drops the blank content and gives the block the whole page, instead of
moving it on and leaving a page of white space behind. Deliberate `PageBreak()`s are not affected.

Blocks are immutable and `Layout` has no side effects, so a parent can lay out a child, decide it
does not like the result (for example, columns that would not line up) and throw the result away.

## 3. Pagination and rendering

`Paginator` lays out the header and footer once, at their natural height, and rejects them if
they need more than half the page. It then repeatedly lays out the body until no remainder is left. Pagination finishes before anything is drawn, so `{pages}` in page numbers is
known when the pages are rendered.

`DocumentRenderer` draws each page's fragments onto a `PdfCanvas`. The canvas takes top-down
coordinates and is the only place where Y is flipped to PDF's bottom-up system. `PdfWriter` then
writes the objects, recording byte offsets for the cross-reference table.

## Design decisions

- **Standard 14 fonts with WinAnsiEncoding.** These fonts need no embedding, which keeps files small
  and the code simple. Their widths are generated from Adobe's AFM files by
  `tools/generate_font_metrics.py`, never typed by hand, so wrapping and right alignment are accurate.
- **One font abstraction, two kinds of font.** Layout only sees `FontFace` (measure text, ascender,
  descender). Per document, each face gets a `FontResource` that encodes text for the content stream
  and writes the font objects: `StandardFontResource` writes WinAnsi literal strings and a Type1
  dictionary; `EmbeddedFontResource` writes two-byte glyph ids in hex strings and a Type0 font.
- **Embedded TrueType as Type0 / Identity-H.** An embedded font becomes a Type0 font with a
  CIDFontType2 descendant, `/CIDToGIDMap /Identity`, a `/W` width array and a `/ToUnicode` map so text
  can be searched and copied. The same `EmbeddedFont.GetGlyphId` is used to measure and to draw, so
  text is always drawn exactly as wide as it was measured.
- **Subsetting that keeps glyph ids.** `TrueTypeSubsetter` empties the glyphs a document does not use
  and rebuilds `glyf` and `loca`. It updates `head` (long offsets, new checksum) and shortens `post`
  (no glyph names). `hhea`, `hmtx`, `maxp`, `OS/2` and the hinting tables are copied as is. `cmap`,
  `name` and the OpenType layout tables are left out, because the PDF addresses glyphs by id. Because glyph ids never
  change, no remapping is needed anywhere. Components of composite glyphs (accented letters such as
  "å" are often built from "a" and a ring) are followed recursively. The subset tag (`ABCDEF+`) is a
  hash of the font name and the glyphs, so output stays deterministic. Fonts whose license forbids
  subsetting are embedded whole; fonts whose license forbids embedding are rejected when loaded.
- **Invariant culture everywhere.** All numbers pass through `PdfFormat.Number`, because on a machine
  using a decimal comma (sv-SE, de-DE) the default formatting would corrupt the file. A test checks this.
- **Own PNG decoder.** It needs no `System.Drawing`, so the library runs on Linux and in containers.
  Alpha becomes a PDF `/SMask`, so transparent logos stay transparent.
- **Deterministic output.** The same input and the same `CreationDate` give byte-identical files, which
  makes snapshot testing easy.
