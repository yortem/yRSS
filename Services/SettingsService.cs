using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using yRSS.Models;

namespace yRSS.Services
{
    public class SettingsService
    {
        private readonly string SETTINGS_FILE;
        private AppSettings _settings = new AppSettings();

        public AppSettings Settings => _settings;

        public SettingsService()
        {
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yRSS");
            Directory.CreateDirectory(appData);
            SETTINGS_FILE = Path.Combine(appData, "settings.json");
        }

        public void LoadSettings()
        {
            if (File.Exists(SETTINGS_FILE))
            {
                try
                {
                    string json = File.ReadAllText(SETTINGS_FILE);
                    _settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
                catch
                {
                    _settings = new AppSettings();
                }
            }
        }

        public void SaveSettings()
        {
            try
            {
                var options = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_settings, options);
                File.WriteAllText(SETTINGS_FILE, json);
            }
            catch { }
        }
    }
}
