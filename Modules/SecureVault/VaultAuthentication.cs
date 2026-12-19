using System;
using System.Security.Cryptography;

namespace ZSecureVault;

// A worker-owned store is never exposed until authentication has completed and
// the UI explicitly accepts it. Cancellation discards the result, not the KDF.
internal sealed class VaultAuthentication : IDisposable
{
    private readonly object gate = new();
    private VaultStore? verified;
    private bool cancelled;
    public bool Cancelled { get { lock(gate) return cancelled; } }

    public string? Run(string path, string password, bool create)
    {
        VaultStore? candidate = null;
        try
        {
            if(Cancelled) return null;
            candidate = new VaultStore(path);
            if(create) candidate.Create(password); else candidate.Unlock(password);
            lock(gate)
            {
                if(!cancelled) { verified = candidate; candidate = null; }
            }
            return null;
        }
        catch(CryptographicException) { return "Wrong password or damaged vault. No data changed."; }
        catch(ArgumentException ex) { return ex.Message; }
        catch(Exception) { return "Unable to open vault. Check file access and available storage."; }
        finally { candidate?.Dispose(); }
    }

    public VaultStore? Take()
    {
        lock(gate)
        {
            if(cancelled) return null;
            var result = verified; verified = null; return result;
        }
    }

    public void Dispose()
    {
        lock(gate) { cancelled = true; verified?.Dispose(); verified = null; }
    }
}
