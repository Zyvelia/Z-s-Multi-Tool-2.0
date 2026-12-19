using System;
using System.IO;

namespace ZSecureVault;

// Called under the module's exclusive vault.lock lease, with the live store locked.
// The selected encrypted bytes are staged once; validation and installation use the same file.
internal static class VaultRecovery
{
    internal static string? Restore(string activePath, string sourcePath, string password)
    {
        var active = Path.GetFullPath(activePath);
        var source = Path.GetFullPath(sourcePath);
        if (string.Equals(active, source, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select a backup, not the active vault file.");
        if (string.IsNullOrEmpty(password)) throw new ArgumentException("Enter the backup's master password.");
        var dir = Path.GetDirectoryName(active)!;
        Directory.CreateDirectory(dir);
        var stage = Path.Combine(dir, ".restore-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool stageCreated = false;
        try
        {
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = input.Length;
                if (length < 52 || length > VaultStore.MaxBytes)
                    throw new InvalidDataException("Backup size is outside the supported vault limits.");
                using var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stageCreated = true;
                // A bounded copy, even if an external writer changes the source length.
                var buffer = new byte[65536];
                long remaining = length;
                while (remaining > 0)
                {
                    int count = input.Read(buffer, 0, (int)Math.Min(remaining, buffer.Length));
                    if (count == 0) throw new InvalidDataException("Backup changed during reading.");
                    output.Write(buffer, 0, count);
                    remaining -= count;
                }
                if (input.ReadByte() != -1) throw new InvalidDataException("Backup changed during reading.");
                output.Flush(true);
            }
            // Existing authenticated decrypt + entry validation. No live store or format changes.
            using (var candidate = new VaultStore(stage)) candidate.Unlock(password);

            if (!File.Exists(active))
            {
                File.Move(stage, active, false); // Never overwrite a file that appeared meanwhile.
                return null;
            }

            var recoveryDir = Path.Combine(dir, "recovery");
            Directory.CreateDirectory(recoveryDir);
            var recovery = Path.Combine(recoveryDir, $"vault-before-restore-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.zvault");
            bool copied = false;
            bool created = false;
            try
            {
                using (var old = new FileStream(active, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var copy = new FileStream(recovery, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    old.CopyTo(copy); // Keep even a damaged current vault, byte-for-byte.
                    copy.Flush(true);
                }
                copied = true;
            }
            finally { if (created && !copied) TryDelete(recovery); }
            // Same-directory replacement; a complete recovery copy exists before this call.
            // Keep the recovery copy even if replacement fails.
            File.Replace(stage, active, null);
            return recovery;
        }
        finally { if (stageCreated) TryDelete(stage); }
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
