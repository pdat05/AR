using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.AR
{
    /// <summary>Thẻ nguyên tử (16 thẻ lõi và mở rộng). Nguyên tố suy ra từ mã thẻ.</summary>
    public sealed class AtomCard : TrackedCard
    {
        public Element Element { get; private set; }

        void Awake()
        {
            if (string.IsNullOrEmpty(CardId)) CardId = gameObject.name;
            if (!Elements.TryParseCardId(CardId, out var e))
                Debug.LogError($"AtomCard: mã thẻ '{CardId}' không phải thẻ nguyên tử");
            Element = e;
        }
    }
}
