using System;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Thin JSON helper around UnityEngine.JsonUtility for the save system (Plan 9): serialises
    /// DTOs compactly and converts malformed JSON into a false result instead of an exception.
    /// </summary>
    public static class SaveJson
    {
        public static string ToJson<T>(T value)
        {
            return value == null ? string.Empty : JsonUtility.ToJson(value, false);
        }

        public static bool TryFromJson<T>(string json, out T value) where T : class
        {
            value = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            try
            {
                value = JsonUtility.FromJson<T>(json);
                return value != null;
            }
            catch (Exception)
            {
                value = null;
                return false;
            }
        }
    }
}
