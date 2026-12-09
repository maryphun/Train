using UnityEngine;

internal static class MenuAudio
{
    internal const string Click = "Button_Click";
    internal const string Apply = "Button_Apply";
    internal const string Error = "Menu_Error";
    internal const string PanelOpen = "Menu_PanelOpen";
    internal const string PanelClose = "Menu_PanelClose";
    internal const string SaveLoad = "Menu_SaveLoad";
    internal const string EndToday = "Button_EndToday";

    internal static void Play(string cue) => AudioManager.Instance.PlaySFX(cue);

    internal static void PlayPanelChange(CanvasGroup group, bool display, string openCue = PanelOpen)
    {
        if (group.blocksRaycasts != display)
            Play(display ? openCue : PanelClose);
    }
}
