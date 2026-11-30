using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace LoginAppFramework
{
    internal static class UiPreferenceStore
    {
        private static readonly object Sync = new();

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InventoryManagement",
            "ui-preferences.json");

        private sealed class PreferenceRoot
        {
            public Dictionary<string, Dictionary<string, double>> Scalars { get; set; }
                = new(StringComparer.OrdinalIgnoreCase);

            public Dictionary<string, Dictionary<string, List<string>>> StringLists { get; set; }
                = new(StringComparer.OrdinalIgnoreCase);
        }

        public static double? LoadScalar(string key)
        {
            lock (Sync)
            {
                var root = LoadRoot();
                string userKey = CurrentUserKey();

                if (root.Scalars.TryGetValue(userKey, out var values) &&
                    values.TryGetValue(key, out double value))
                {
                    return value;
                }

                return null;
            }
        }

        public static void SaveScalar(string key, double value)
        {
            lock (Sync)
            {
                try
                {
                    var root = LoadRoot();
                    string userKey = CurrentUserKey();

                    if (!root.Scalars.TryGetValue(userKey, out var values))
                    {
                        values = new Dictionary<string, double>(
                            StringComparer.OrdinalIgnoreCase);
                        root.Scalars[userKey] = values;
                    }

                    values[key] = value;
                    SaveRoot(root);
                }
                catch
                {
                    // Preferences are best-effort.
                }
            }
        }

        public static List<string> LoadStringList(string key)
        {
            lock (Sync)
            {
                var root = LoadRoot();
                string userKey = CurrentUserKey();

                if (root.StringLists.TryGetValue(userKey, out var lists) &&
                    lists.TryGetValue(key, out var values))
                {
                    return values?.ToList() ?? new List<string>();
                }

                return new List<string>();
            }
        }

        public static void SaveStringList(string key, IEnumerable<string> values)
        {
            lock (Sync)
            {
                try
                {
                    var root = LoadRoot();
                    string userKey = CurrentUserKey();

                    if (!root.StringLists.TryGetValue(userKey, out var lists))
                    {
                        lists = new Dictionary<string, List<string>>(
                            StringComparer.OrdinalIgnoreCase);
                        root.StringLists[userKey] = lists;
                    }

                    lists[key] = values?
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Select(value => value.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList()
                        ?? new List<string>();

                    SaveRoot(root);
                }
                catch
                {
                    // Preferences are best-effort.
                }
            }
        }

        private static string CurrentUserKey()
            => string.IsNullOrWhiteSpace(SessionManager.CurrentUser?.Username)
                ? "default"
                : SessionManager.CurrentUser.Username.Trim().ToLowerInvariant();

        private static PreferenceRoot LoadRoot()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return new PreferenceRoot();

                string json = File.ReadAllText(FilePath);
                var root = JsonSerializer.Deserialize<PreferenceRoot>(json)
                    ?? new PreferenceRoot();

                root.Scalars ??=
                    new Dictionary<string, Dictionary<string, double>>(
                        StringComparer.OrdinalIgnoreCase);

                root.StringLists ??=
                    new Dictionary<string, Dictionary<string, List<string>>>(
                        StringComparer.OrdinalIgnoreCase);

                return root;
            }
            catch
            {
                return new PreferenceRoot();
            }
        }

        private static void SaveRoot(PreferenceRoot root)
        {
            string directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            string json = JsonSerializer.Serialize(
                root,
                new JsonSerializerOptions { WriteIndented = true });

            File.WriteAllText(FilePath, json);
        }
    }
}
