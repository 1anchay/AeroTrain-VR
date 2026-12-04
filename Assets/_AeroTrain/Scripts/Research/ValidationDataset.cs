using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace AeroTrain
{
    [Serializable]
    public sealed class DatasetManifest
    {
        public string id, format_version, source, provenance, conditions, units, missing_policy, permission, purpose, sha256;
        public double frequency_hz;
        public string equipment, uncertainty, data_class;
        public string[] source_sessions;
        public bool synthetic;
    }

    [Serializable]
    public struct ValidationObservation
    {
        public string id;
        public double seconds, voltage_v, current_a, temperature_c;
    }

    public sealed class DatasetException : Exception
    {
        public DatasetException(string message) : base(message) { }
    }

    public sealed class ValidationDataset : IIndependentMeasurements
    {
        public const int LimitBytes = 8 * 1024 * 1024;
        public const string Units = "s,V,A,degC", Format = "measurements-1";
        public const string CsvHeader = "id,seconds,voltage_v,current_a,temperature_c";

        [Serializable]
        sealed class JsonRows { public ValidationObservation[] observations; }

        public DatasetManifest Manifest { get; }
        public IReadOnlyList<ValidationObservation> Observations { get; }
        public string Provenance => Manifest.provenance;

        ValidationDataset(DatasetManifest manifest, ValidationObservation[] observations)
        {
            Manifest = manifest;
            Observations = Array.AsReadOnly(observations);
        }

        public static ValidationDataset Load(string manifestPath, string path)
        {
            byte[] Read(string file)
            {
                using var stream = File.OpenRead(file);
                if (stream.Length > LimitBytes) throw new DatasetException("Файл превышает лимит 8 МиБ.");
                byte[] bytes = new byte[(int)stream.Length];
                using var input = new BinaryReader(stream);
                if (input.Read(bytes, 0, bytes.Length) != bytes.Length || stream.ReadByte() != -1)
                    throw new DatasetException("Размер файла изменился во время чтения.");
                return bytes;
            }
            return Import(Decode(Read(manifestPath)), Read(path), Path.GetExtension(path));
        }

        public static ValidationDataset Import(string manifestJson, byte[] payload, string extension)
        {
            if (string.IsNullOrWhiteSpace(manifestJson) || payload == null || payload.Length > LimitBytes || manifestJson.Length > LimitBytes)
                throw new DatasetException("Некорректный размер импорта.");
            var manifest = Parse<DatasetManifest>(manifestJson);
            bool sourceFlagPresent = System.Text.RegularExpressions.Regex.Matches(manifestJson, "\"synthetic\"\\s*:\\s*(true|false)(?=\\s*[,}])").Count == 1;
            if (manifest == null || !sourceFlagPresent || manifest.format_version is not (Format or "measurements-2") || manifest.units != Units ||
                (!manifest.synthetic && string.Equals(manifest.source?.Trim(), "synthetic", StringComparison.OrdinalIgnoreCase)))
                throw new DatasetException("Несовместимая версия или единицы измерения.");
            if (new[] { manifest.id, manifest.source, manifest.provenance, manifest.conditions,
                manifest.missing_policy, manifest.permission }.Any(string.IsNullOrWhiteSpace) ||
                manifest.purpose is not ("calibration" or "verification") ||
                !double.IsFinite(manifest.frequency_hz) || manifest.frequency_hz <= 0 ||
                !string.Equals(manifest.sha256, Hash(payload), StringComparison.OrdinalIgnoreCase))
                throw new DatasetException("Неполный манифест или несовпадающий SHA-256.");

            if (manifest.format_version == "measurements-2" &&
                (manifest.data_class is not ("synthetic" or "calibration" or "validation" or "experimental" or "qa") ||
                 (manifest.data_class == "synthetic" && !manifest.synthetic) ||
                 (manifest.synthetic && manifest.data_class is not ("synthetic" or "qa")) ||
                 (manifest.data_class == "calibration" && manifest.purpose != "calibration") ||
                 (manifest.data_class is "validation" or "experimental" && manifest.purpose != "verification") ||
                 string.IsNullOrWhiteSpace(manifest.equipment) || string.IsNullOrWhiteSpace(manifest.uncertainty) ||
                 manifest.source_sessions == null || manifest.source_sessions.Length == 0 ||
                 manifest.source_sessions.Any(string.IsNullOrWhiteSpace) ||
                 manifest.source_sessions.Distinct(StringComparer.OrdinalIgnoreCase).Count() != manifest.source_sessions.Length))
                throw new DatasetException("Манифест measurements-2 требует класс, оборудование, неопределённость и уникальные исходные сессии.");

            string content = Decode(payload);
            ValidationObservation[] rows = extension.ToLowerInvariant() switch
            {
                ".csv" => ReadCsv(content),
                ".json" => ReadJson(content),
                _ => throw new DatasetException("Поддерживаются только CSV и JSON.")
            };
            var ids = new HashSet<string>(StringComparer.Ordinal);
            double previous = -1;
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.id) || !ids.Add(row.id))
                    throw new DatasetException("Отсутствующий или повторяющийся идентификатор.");
                if (!double.IsFinite(row.seconds) || row.seconds < 0 || row.seconds <= previous ||
                    !double.IsFinite(row.voltage_v) || !double.IsFinite(row.current_a) || !double.IsFinite(row.temperature_c))
                    throw new DatasetException("Требуются конечные числовые значения и возрастающие метки времени.");
                previous = row.seconds;
            }
            return new ValidationDataset(manifest, rows);
        }

        static T Parse<T>(string text) where T : class
        {
            try { return JsonUtility.FromJson<T>(text); }
            catch (ArgumentException) { throw new DatasetException("Повреждённый JSON."); }
        }

        static ValidationObservation[] ReadJson(string text)
        {
            // JsonUtility fills absent numeric members with zero. Validate the original keys first.
            var rows = Parse<JsonRows>(text)?.observations ?? throw new DatasetException("Нет массива observations.");
            var records = System.Text.RegularExpressions.Regex.Matches(text, @"\{[^{}]*\}");
            if (records.Count != rows.Length) throw new DatasetException("Ожидаются плоские записи JSON.");
            foreach (System.Text.RegularExpressions.Match record in records)
                foreach (string key in CsvHeader.Split(','))
                {
                    string value = key == "id" ? "\"[A-Za-z0-9_-]+\"" : @"-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?";
                    int count = System.Text.RegularExpressions.Regex.Matches(record.Value,
                        "\"" + key + "\"\\s*:\\s*" + value + @"\s*(?=,|\})").Count;
                    if (count != 1) throw new DatasetException("Отсутствующие, повторные или несовместимые поля JSON.");
                }
            return rows;
        }

        static ValidationObservation[] ReadCsv(string text)
        {
            using var reader = new StringReader(text);
            if (reader.ReadLine() != CsvHeader) throw new DatasetException("Некорректный заголовок CSV.");
            var rows = new List<ValidationObservation>();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] fields = line.Split(',');
                if (fields.Length != 5) throw new DatasetException("Пропуск поля или некорректный CSV.");
                rows.Add(new ValidationObservation { id = fields[0], seconds = Number(fields[1]),
                    voltage_v = Number(fields[2]), current_a = Number(fields[3]), temperature_c = Number(fields[4]) });
            }
            return rows.ToArray();
        }

        static double Number(string value) =>
            double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) ? result :
                throw new DatasetException("Недопустимое числовое значение.");

        static string Decode(byte[] bytes)
        {
            try { return new UTF8Encoding(false, true).GetString(bytes).TrimStart('\ufeff'); }
            catch (DecoderFallbackException) { throw new DatasetException("Ожидается UTF-8."); }
        }

        public static string Hash(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        public static void CheckSplit(ValidationDataset calibration, ValidationDataset verification)
        {
            if (calibration.Manifest.purpose != "calibration" || verification.Manifest.purpose != "verification" ||
                string.Equals(calibration.Manifest.sha256, verification.Manifest.sha256, StringComparison.OrdinalIgnoreCase) ||
                (calibration.Manifest.source_sessions ?? Array.Empty<string>()).Intersect(verification.Manifest.source_sessions ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase).Any() ||
                calibration.Observations.Select(r => r.id).Intersect(verification.Observations.Select(r => r.id), StringComparer.Ordinal).Any())
                throw new DatasetException("Калибровочная и проверочная выборки должны быть независимыми.");
        }

        public IEnumerable<IndependentMeasurement> Read() => Observations.Select(row => new IndependentMeasurement
        { seconds = row.seconds, voltageV = row.voltage_v, currentA = row.current_a, temperatureC = row.temperature_c });
    }
}
