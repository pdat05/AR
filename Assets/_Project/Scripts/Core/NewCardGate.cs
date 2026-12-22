namespace MoleculeAR.Core
{
    /// <summary>
    /// Chặn thẻ "ma": hoa văn trong khung cảnh đôi khi bị đọc nhầm thành mã thẻ (hay gặp nhất là H₂O), thường chỉ một
    /// lần dò rồi mất. Thẻ chưa thấy gần đây chỉ được nhận khi có Confirm lần đọc liên tiếp ở cùng chỗ trên ảnh, mã đúng
    /// cả 16 bit và sai số chiếu lại nhỏ. Thẻ đang theo dõi thì nhận mọi lần đọc, nên nghiêng hay mờ một chút không mất.
    /// Ngưỡng chọn theo số đo với thẻ in trên Redmi Note 13 Pro 5G ngày 22/12: 164 lần hiện thẻ ma còn 2,
    /// thẻ thật hiện trễ thêm khoảng 0,06 s.
    /// </summary>
    public sealed class NewCardGate
    {
        /// <summary>Số lần đọc cần có để nhận một thẻ mới.</summary>
        public const int Confirm = 2;
        /// <summary>Hai lần đọc cách nhau quá chừng này giây thì đếm lại từ đầu.</summary>
        public const float ConfirmGap = 0.3f;
        /// <summary>Thẻ đã nhận mà mất quá chừng này giây thì phải xác nhận lại.</summary>
        public const float KeepFor = 1f;
        /// <summary>Sai số chiếu lại tối đa của thẻ mới, pixel (thẻ thật: 99% dưới 1,3).</summary>
        public const float MaxError = 1.5f;

        bool _active;
        int _count;
        float _lastSeen, _lastCandidate, _x, _y;

        /// <summary>Đưa một lần đọc vào (tâm và cạnh marker tính bằng pixel). Trả về true nếu được tính là thẻ thật.</summary>
        public bool Accept(int fixedBits, float error, float x, float y, float side, float now)
        {
            if (_active && now - _lastSeen <= KeepFor) { _lastSeen = now; return true; }
            _active = false;
            if (fixedBits > 0 || error > MaxError) return false;

            float dx = x - _x, dy = y - _y;
            bool same = _count > 0 && now - _lastCandidate <= ConfirmGap && dx * dx + dy * dy < side * side;
            _count = same ? _count + 1 : 1;
            _x = x; _y = y; _lastCandidate = now;
            if (_count < Confirm) return false;

            _count = 0;
            _active = true;
            _lastSeen = now;
            return true;
        }
    }
}
