// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.Controls;

[Flags]
internal enum PadCanvasGestures
{
    None = 0,
    MiddlePan = 1,
    SpacePan = 2,
    LeftPress = 4,
    BoxSelect = 8,
}
