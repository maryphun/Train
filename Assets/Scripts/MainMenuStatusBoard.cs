using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuStatusBoard : MonoBehaviour
{
    [SerializeField] private StatRow monstrificationProgress;
    [SerializeField] private StatRow mental;
    [SerializeField] private StatRow sexual;
    [SerializeField] private StatRow physical;

    private void OnEnable()
    {
        PlayerProfile.CharacterStatsUpdated += Refresh;
        Refresh();
    }

    private void OnDisable() => PlayerProfile.CharacterStatsUpdated -= Refresh;

    private void Refresh()
    {
        monstrificationProgress?.SetValue(PlayerProfile.MonstrificationProgress);
        mental?.SetValue(PlayerProfile.Mental);
        sexual?.SetValue(PlayerProfile.Sexual);
        physical?.SetValue(PlayerProfile.Physical);
    }

    [Serializable]
    private class StatRow
    {
        private const int DisplayMaximum = 100;

        [SerializeField] private TMP_Text valueLabel;
        [SerializeField] private Slider bar;

        public void SetValue(int value)
        {
            if (valueLabel != null)
                valueLabel.text = $"{value}/{DisplayMaximum}";
            if (bar != null)
                bar.SetValueWithoutNotify(Mathf.Clamp01((float)value / DisplayMaximum));
        }
    }
}
