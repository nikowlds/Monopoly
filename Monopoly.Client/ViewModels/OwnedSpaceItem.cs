namespace Monopoly.Client.ViewModels
{
    /// <summary>One of my properties in the list of the actions panel.</summary>
    public sealed class OwnedSpaceItem
    {
        public OwnedSpaceItem(int index, string name, string buildingsText, int level)
        {
            Index = index;
            Name = name;
            Level = level;
            Text = buildingsText.Length > 0 ? name + " (" + buildingsText + ")" : name;
        }

        public int Index { get; }
        public string Name { get; }

        /// <summary>0 = no buildings, 1..maxHouses = houses, above = hotel (as in the server state).</summary>
        public int Level { get; }

        public string Text { get; }
    }
}
