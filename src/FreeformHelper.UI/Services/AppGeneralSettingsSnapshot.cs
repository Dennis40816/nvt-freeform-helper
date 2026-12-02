// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Infrastructure.Project;

namespace FreeformHelper.UI.Services;

/// <summary>The app general settings as last loaded or saved, replaced as one value.</summary>
internal sealed record AppGeneralSettingsSnapshot(UiViewSnapshot View, UiImportSnapshot Import);
