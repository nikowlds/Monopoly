namespace Monopoly.Core.Events
{
    public enum BankruptcyReason
    {
        /// <summary>The player pressed the bankruptcy button.</summary>
        Declared,

        /// <summary>After selling everything the balance was still negative.</summary>
        CouldNotCoverDebt
    }
}
