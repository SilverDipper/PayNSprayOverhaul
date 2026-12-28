using System;
using System.IO;
using System.Globalization;

namespace PayNSprayOverhaul {
    internal sealed class DebugLogger {
        private readonly string path;
        private readonly System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
        public DebugLogger(string path) { this.path = path; }
        public void Write(string message) {
            File.AppendAllText(path, DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " +" + timer.ElapsedMilliseconds + "ms [GarageProbe] " + message + Environment.NewLine);
        }
    }
}
