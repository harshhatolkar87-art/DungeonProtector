namespace GridSystem
{
    /// <summary>
    /// The set of terrain layers a grid cell can be painted with.
    /// Add new entries here as your game needs more terrain types
    /// (e.g. Sand, Forest, Bridge...). Then create a matching
    /// GridLayerDefinition asset for it.
    /// </summary>
    public enum GridLayerType
    {
        Ground,
        River,
        Lava,
        Cliff
    }
}