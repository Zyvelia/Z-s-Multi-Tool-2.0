using System;

namespace ZSecureVault;

// The existing authenticator uses 30-second UTC periods. No independent countdown clock.
internal readonly record struct TotpCountdown(long UnixSeconds,long Period,double Remaining)
{
    public int Seconds => (int)Math.Ceiling(Remaining);
    public double Fraction => Remaining / 30.0;
    public int Warning => Remaining <= 5 ? 2 : Remaining <= 10 ? 1 : 0;
    public static TotpCountdown At(DateTimeOffset utc)
    {
        long milliseconds=utc.ToUnixTimeMilliseconds();
        long remainder=milliseconds%30000;
        if(remainder<0)remainder+=30000;
        return new(utc.ToUnixTimeSeconds(),(milliseconds-remainder)/30000,(30000-remainder)/1000.0);
    }
}
