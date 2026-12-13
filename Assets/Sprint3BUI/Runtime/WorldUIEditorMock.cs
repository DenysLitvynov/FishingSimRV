#if UNITY_EDITOR
namespace FishingRV.UI
{
    // Compatibilidad con escenas antiguas. Los prefabs nuevos usan GameUIMockTester.
    public sealed class WorldUIEditorMock : GameUIMockTester { }
}
#endif
