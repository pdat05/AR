using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using MoleculeAR.Core;
using UnityEngine;

namespace MoleculeAR.Game
{
    /// <summary>
    /// Ghi kết quả từng nhiệm vụ và câu hỏi theo lược đồ mục 7.4 (C-803), mỗi dòng một bản ghi JSON.
    /// Chỉ ghi mã người tham gia, không ghi họ tên. Xuất CSV mở được bằng Excel (C-902).
    /// </summary>
    public static class ResultLogger
    {
        public static string Directory => Application.persistentDataPath;
        public static string JsonPath => Path.Combine(Directory, "results.jsonl");
        public static string CsvPath => Path.Combine(Directory, "results.csv");
        public static string ErrorLogPath => Path.Combine(Directory, "errors.jsonl");

        public static void LogTask(TaskSession s, float now)
        {
            Append(JsonPath, new Dictionary<string, object>
            {
                ["participant"] = AppSession.ParticipantId,
                ["group"] = AppSession.Group,
                ["taskId"] = s.Spec.TaskId,
                ["acceptedId"] = s.AcceptedId,
                ["attempts"] = s.Attempts,
                ["errors"] = s.Errors.ToList(),
                ["seconds"] = Math.Round(s.Seconds(now), 1),
                ["stars"] = s.Completed ? s.Stars : 0,
                ["timestamp"] = Timestamp(),
            });
        }

        public static void LogQuestion(string questionId, int chosen, bool correct, float seconds)
        {
            Append(JsonPath, new Dictionary<string, object>
            {
                ["participant"] = AppSession.ParticipantId,
                ["group"] = AppSession.Group,
                ["taskId"] = questionId,
                ["acceptedId"] = chosen.ToString(CultureInfo.InvariantCulture),
                ["attempts"] = 1,
                ["errors"] = correct ? new List<string>() : new List<string> { "WrongAnswer" },
                ["seconds"] = Math.Round(seconds, 1),
                ["stars"] = correct ? 1 : 0,
                ["timestamp"] = Timestamp(),
            });
        }

        /// <summary>Log lỗi theo loại để thống kê lỗi thường gặp (B-803): loại lỗi, chất, thời gian.</summary>
        public static void LogError(string mode, ValidationResult r, string taskId = null)
        {
            Append(ErrorLogPath, new Dictionary<string, object>
            {
                ["participant"] = AppSession.ParticipantId,
                ["mode"] = mode,
                ["taskId"] = taskId,
                ["state"] = r.State.ToString(),
                ["composition"] = r.CompositionLabel,
                ["moleculeId"] = r.MoleculeId,
                ["overBonded"] = r.OverBondedElement?.ToString(),
                ["timestamp"] = Timestamp(),
            });
        }

        static string Timestamp() => DateTimeOffset.Now.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

        static void Append(string path, Dictionary<string, object> record)
        {
            try
            {
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.AppendAllText(path, MiniJson.Serialize(record) + "\n", new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.LogError("Không ghi được log: " + e.Message);
            }
        }

        public static List<Dictionary<string, object>> ReadAll()
        {
            var list = new List<Dictionary<string, object>>();
            if (!File.Exists(JsonPath)) return list;
            foreach (var line in File.ReadAllLines(JsonPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                try { list.Add(MiniJson.Obj(MiniJson.Parse(line))); } catch { /* bỏ dòng hỏng */ }
            }
            return list;
        }

        /// <summary>Xuất CSV (UTF-8 có BOM, dấu phẩy) để mở bằng Excel. Trả về đường dẫn file.</summary>
        public static string ExportCsv()
        {
            var cols = new[] { "participant", "group", "taskId", "acceptedId", "attempts", "errors", "seconds", "stars", "timestamp" };
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols));
            foreach (var r in ReadAll())
            {
                sb.AppendLine(string.Join(",", cols.Select(c =>
                {
                    r.TryGetValue(c, out var v);
                    string s = v is List<object> l ? string.Join(";", l) :
                               v is double d ? d.ToString(CultureInfo.InvariantCulture) : v?.ToString() ?? "";
                    return s.Contains(",") || s.Contains("\"") ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
                })));
            }
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true));
            return CsvPath;
        }

        public static void Clear()
        {
            if (File.Exists(JsonPath)) File.Delete(JsonPath);
            if (File.Exists(ErrorLogPath)) File.Delete(ErrorLogPath);
        }
    }
}
