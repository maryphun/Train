using System;

[Serializable]
public struct CharacterStatChanges
{
    public int monstrificationProgress;
    public int mental;
    public int physical;
    public int sexual;

    internal void Apply()
    {
        PlayerProfile.MonstrificationProgress = AddDelta(PlayerProfile.MonstrificationProgress, monstrificationProgress);
        PlayerProfile.Mental = AddDelta(PlayerProfile.Mental, mental);
        PlayerProfile.Physical = AddDelta(PlayerProfile.Physical, physical);
        PlayerProfile.Sexual = AddDelta(PlayerProfile.Sexual, sexual);
    }

    internal static int AddDelta(int current, int delta)
    {
        long result = (long)current + delta;
        return (int)Math.Clamp(result, int.MinValue, int.MaxValue);
    }
}
