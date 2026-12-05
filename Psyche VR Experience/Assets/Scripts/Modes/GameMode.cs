namespace PsycheVR.Modes
{
    /// <summary>
    /// The ways the single Bedroom scene can be run.
    /// Story: the narrative experience, starting at the mission control desk.
    /// Event: the kiosk experience, starting in the mission-control event room.
    /// Select: neither is running yet; the player is choosing between them (<see cref="ModeSelectScreen"/>).
    /// New values go at the end: the config asset and the scene store these by number.
    /// </summary>
    public enum GameMode
    {
        Story,
        Event,
        Select
    }
}
