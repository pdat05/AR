using System.Text.RegularExpressions;

namespace MoleculeAR.Core
{
    /// <summary>
    /// Ngắt dòng đẹp cho tiếng Việt: đổi một số dấu cách thành dấu cách không ngắt, để từ ghép và số kèm đơn vị
    /// không bị tách ra hai dòng, và dòng cuối đoạn không chỉ còn một chữ. Câu ngắn (nhãn, nút, ô bảng) giữ nguyên.
    /// </summary>
    public static class TextFlow
    {
        const char Nbsp = '\u00a0';
        const int MinWords = 6, MaxTailWords = 3, MinTailLength = 7;

        static readonly Regex Compounds = new Regex(
            @"\b(hoá trị|hóa trị|hoá học|hóa học|khí hiếm|nguyên tử|nguyên tố|phân tử|liên kết|cấu hình|bền vững|tinh thể|tỉ lệ|quy tắc|" +
            @"góp chung|dùng chung|hạt nhân|điện tích|kim loại|phi kim|tĩnh điện|hợp chất|công thức|cấu tạo|độ âm điện|năng lượng|" +
            @"nóng chảy|dẫn điện|hoạt động|câu hỏi|xu hướng|hình thành|tạo thành|phân cực|xen phủ|chuyển động|tự do|trả lời|ôn tập|lộ trình|" +
            @"làm lại|tiếp tục|hoàn thành|kết hợp|thành phần|mô hình|sơ đồ|khối lượng|lần lượt|bao nhiêu|thế nào)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static readonly Regex Numbers = new Regex(@"(?<=\d) (?=(electron|cặp|ion|thẻ|câu|lớp|nguyên|phân|liên|kJ|mol|pm|°C|sao)\b)", RegexOptions.CultureInvariant);

        public static string Tidy(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(' ') < 0) return text;
            if (text.IndexOf('\n') < 0) return TidyLine(text);
            var lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++) lines[i] = TidyLine(lines[i]);
            return string.Join("\n", lines);
        }

        static string TidyLine(string line)
        {
            int words = 1;
            foreach (char c in line) if (c == ' ') words++;
            if (words < MinWords) return line;
            line = Compounds.Replace(line, m => m.Value.Replace(' ', Nbsp));
            line = Numbers.Replace(line, Nbsp.ToString());
            if (line.IndexOf('<') >= 0) return line; // có thẻ định dạng: không đếm được độ dài phần cuối
            // Gộp các chữ cuối cho tới khi dòng cuối đủ dài, nhiều nhất ba chữ.
            var chars = line.ToCharArray();
            for (int i = chars.Length - 1, tail = 1; i > 0 && tail < MaxTailWords; i--)
            {
                if (chars[i] == Nbsp) { tail++; continue; }
                if (chars[i] != ' ') continue;
                if (tail > 1 && chars.Length - 1 - i >= MinTailLength) break;
                chars[i] = Nbsp;
                tail++;
            }
            return new string(chars);
        }
    }
}
