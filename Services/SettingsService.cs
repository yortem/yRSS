using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using yRSS.Models;

namespace yRSS.Services
{
    public class SettingsService
    {
        private const string SETTINGS_FILE = "settings.json";
        private AppSettings _settings = new AppSettings();

        public AppSettings Settings => _settings;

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
                string json = JsonSerializer.Serialize(_settings);
                File.WriteAllText(SETTINGS_FILE, json);
            }
            catch { }
        }
    }
}
