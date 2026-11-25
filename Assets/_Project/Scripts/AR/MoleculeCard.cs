namespace MoleculeAR.AR
{
    /// <summary>Thẻ phân tử dùng cho liên kết hydrogen: M-H2O-A, M-H2O-B, M-NH3-A, M-HF-A, M-CH4-A.</summary>
    public sealed class MoleculeCard : TrackedCard
    {
        public string MoleculeId => GameData.Db.MoleculeIdForCard(CardId);
    }
}
