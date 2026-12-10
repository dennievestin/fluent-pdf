# Third-party notices

FluentPdf has no third-party code dependencies. The library includes data derived from the Adobe source
below; the samples and tests also use the Noto Sans fonts.

## Adobe Core 14 AFM font metrics

`src/FluentPdf/Fonts/StandardFontMetrics.g.cs` holds glyph widths and vertical metrics extracted from
Adobe's Core 14 AFM files by `tools/generate_font_metrics.py`. It is a modified derivative, not an AFM file.

> Copyright (c) 1985, 1987, 1989, 1990, 1997 Adobe Systems Incorporated. All Rights Reserved.
>
> This file and the 14 PostScript(R) AFM files it accompanies may be used, copied, and distributed for
> any purpose and without charge, with or without modification, provided that all copyright notices are
> retained; that the AFM files are not distributed without this file; that all modifications to this file
> or any of the AFM files are prominently noted in the modified file(s); and that this paragraph is not
> modified. Adobe Systems has no responsibility or obligation to support the use of the AFM files.

Helvetica and Times are trademarks of Linotype-Hell AG and/or its subsidiaries. The fonts themselves are not
included: PDF readers supply them.

## Noto Sans (samples and tests only)

`samples/FluentPdf.Samples/assets/fonts/NotoSans-*.ttf` are the Noto Sans fonts from the Noto project
(https://github.com/notofonts/latin-greek-cyrillic), unmodified. The tests use the same files. They are
not part of the FluentPdf library or its NuGet package.

> Copyright 2022 The Noto Project Authors (https://github.com/notofonts/latin-greek-cyrillic)
>
> This Font Software is licensed under the SIL Open Font License, Version 1.1.

The full license text is in `samples/FluentPdf.Samples/assets/fonts/OFL.txt`.
