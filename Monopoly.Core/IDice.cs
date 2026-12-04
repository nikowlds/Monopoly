namespace Monopoly.Core
{
    /// <summary>Injectable random source so game rules can be tested deterministically.</summary>
    public interface IDice
    {
        /// <summary>Returns a value in range [1, sides].</summary>
        int Roll(int sides);
    }
}
