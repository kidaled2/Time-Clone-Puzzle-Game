/// <summary>"Time's up" failure card: restart the level or return to the main menu.</summary>
public sealed class TimeUpBanner : LevelResultScreen
{
    public void Show()
    {
        Reveal();
    }
}
