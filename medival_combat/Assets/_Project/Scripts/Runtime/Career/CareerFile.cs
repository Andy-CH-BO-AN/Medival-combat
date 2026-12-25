using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MedievalCombat.Career
{
    /// <summary>
    /// The one file a career is kept in. It is written beside the old one and then takes its place, so a crash
    /// half way leaves the old one whole; the one before is kept as a backup. A file that cannot be read is
    /// set aside, never thrown away.
    /// </summary>
    public sealed class CareerFile
    {
        private readonly string _path;

        public CareerFile(string path) => _path = path;

        /// <summary>The player's own.</summary>
        public static CareerFile Own => new CareerFile(Path.Combine(Folder ?? Application.persistentDataPath, "career.json"));

        /// <summary>Where the player's own is kept, if not where the game keeps its files. For tests, which must not touch it.</summary>
        public static string Folder { get; set; }

        private string Backup => _path + ".bak";

        /// <summary>The career kept here, or a new one.</summary>
        public CareerData Load() => Read(_path) ?? Read(Backup) ?? CareerData.New();

        /// <summary>Whether it was written; if not, the old file is as it was.</summary>
        public bool Save(CareerData data)
        {
            string fresh = _path + ".new";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                byte[] text = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(fresh, FileMode.Create, FileAccess.Write))
                {
                    stream.Write(text, 0, text.Length);
                    stream.Flush(true); // on the disk before it takes the old one's place
                }

                if (File.Exists(_path))
                {
                    File.Replace(fresh, _path, Backup);
                }
                else
                {
                    File.Move(fresh, _path);
                }

                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Career] could not be saved: {e.Message}");
                return false;
            }
        }

        private static CareerData Read(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            string why;
            try
            {
                var data = JsonUtility.FromJson<CareerData>(File.ReadAllText(path));
                if (data != null && data.version >= 1 && data.version <= CareerData.Latest)
                {
                    return data;
                }

                why = data == null || data.version < 1 ? "no career in it" : $"made by a later version of the game ({data.version})";
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                why = e.Message;
            }

            Debug.LogWarning($"[Career] {path} cannot be read and is set aside: {why}");
            try
            {
                // Moved, not copied: the next save would make it the backup, in place of a good one.
                File.Delete(path + ".unreadable");
                File.Move(path, path + ".unreadable");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Career] nor could it be set aside: {e.Message}");
            }

            return null;
        }
    }
}
