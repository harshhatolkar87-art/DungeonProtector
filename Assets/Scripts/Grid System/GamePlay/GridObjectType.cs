namespace GridSystem
{
    /// <summary>
    /// The categories of gameplay objects that can be placed on top of grid cells
    /// at runtime. Add new entries here as your game needs more object types
    /// (e.g. Obstacle, Totem...), then create a matching Definition subclass for it.
    /// </summary>
    public enum GridObjectType
    {
        Wall,
        Trap,
        Spell,
        Hero
    }
}