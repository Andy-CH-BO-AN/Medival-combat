namespace MedievalCombat.Environment
{
    /// <summary>
    /// Supported arena weather and time-of-day presets. Clear (0) is the default late-afternoon
    /// colosseum baseline; the remaining six cover overcast, precipitation, and time of day.
    /// </summary>
    public enum WeatherKind
    {
        Clear = 0,
        Cloudy = 1,
        Rain = 2,
        Snow = 3,
        Dusk = 4,
        Dawn = 5,
        Night = 6,
    }
}
