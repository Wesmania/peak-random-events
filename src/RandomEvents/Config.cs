using BepInEx.Configuration;

namespace RandomEvents;

public class EventsConfig
{
    public ConfigEntry<int> EventCount;

    public EventsConfig(ConfigFile c)
    {
        EventCount = c.Bind("Config", "EventCount", 2, "How many events should be selected per biome.");
    }
}