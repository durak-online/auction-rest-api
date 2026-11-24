namespace Auction.Infrastructure;

public static class DotEnvLoader
{
    public static void LoadFromParents(string fileName = ".env", int maxDepth = 4)
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (var i = 0; i <= maxDepth && dir != null; i++, dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, fileName);
            if (!File.Exists(path)) continue;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#')) continue;

                var idx = line.IndexOf('=');
                if (idx <= 0) continue;

                var key = line[..idx].Trim();
                var value = line[(idx + 1)..].Trim().Trim('"', '\'');

                // Не перетираем реальные env-переменные (Docker / K8s / CI)
                if (Environment.GetEnvironmentVariable(key) is null)
                {
                    Environment.SetEnvironmentVariable(key, value);
                }
            }

            return;
        }
    }
}