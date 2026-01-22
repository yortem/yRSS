using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace yRSS.Services
{
    public class ReadStatusService
    {
        private readonly string _filePath;
        private HashSet<string> _readIds = new HashSet<string>();
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

        public ReadStatusService()
        {
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "yRSS");
            Directory.CreateDirectory(appData);
            _filePath = Path.Combine(appData, "read_status.json");
            Load();
        }

        private void Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    var list = JsonSerializer.Deserialize<List<string>>(json);
                    if (list != null) _readIds = new HashSet<string>(list);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading read status: {ex.Message}");
            }
        }

        public async Task SaveAsync()
        {
            await _semaphore.WaitAsync();
            try
            {
                string json = JsonSerializer.Serialize(new List<string>(_readIds));
                await File.WriteAllTextAsync(_filePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error saving read status: {ex.Message}");
            }
            finally
            {
                _semaphore.Release();
            }
        }

        public bool IsRead(string id) => _readIds.Contains(id);

        public void MarkAsRead(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            _readIds.Add(id);
        }

        public void MarkAsUnread(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            _readIds.Remove(id);
        }

        public void Clear() => _readIds.Clear();
    }
}
