// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace FreeformHelper.UI.CadEditing;

internal interface IDxfEditActions
{
    void DeleteSelectedCadPads();
    void RestoreLastDeletedCadPads();
    void RestoreAllHiddenCadPads();
    void CombineSelectedCadPads();
    void ClearCombinedCadPads();
    void ResetAllDxfEdits();
    void MoveSelectedCadPadsToLayer();
    void CreateLayerAndMoveSelectedCadPads();
    void RotateSelectedCadPads();
    void RestoreHiddenOrMergedPads(IReadOnlyCollection<int> cadPadIds, bool fromHiddenRows);
    void ToggleDuplicateEntries(IReadOnlyList<int> cadPadIds, bool hide);
    void RestoreLayers(IReadOnlyCollection<int> cadPadIds);
    void RestoreGeometry(int cadPadId);
    HashSet<int> GetRotationTargetCadIds();
}
