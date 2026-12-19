using System.IO;
using System.Runtime.InteropServices;
namespace ZMediaDownloader;

// Windows 10/11 system SQLite: no native DLL is downloaded or included in a zmod.
internal sealed class WindowsSqlite : IDisposable
{
    private IntPtr db;
    internal WindowsSqlite(string path,bool create=false,bool readOnly=false)
    {
        if(create&&readOnly)throw new ArgumentException("Cannot create a read-only database.");
        int rc=Native.sqlite3_open_v2(path,out db,(readOnly?1:2)|(create?4:0)|0x10000,IntPtr.Zero);
        try{Check(rc);Check(Native.sqlite3_busy_timeout(db,5000));}
        catch{Dispose();throw;}
    }
    internal void Check(int rc){if(rc!=0)throw new IOException($"SQLite ({rc}): "+(db==IntPtr.Zero?"Cannot open database":Marshal.PtrToStringUTF8(Native.sqlite3_errmsg(db))));}
    internal Statement Prepare(string sql){int rc=Native.sqlite3_prepare_v2(db,sql,-1,out var statement,IntPtr.Zero);if(rc!=0){if(statement!=IntPtr.Zero)Native.sqlite3_finalize(statement);Check(rc);}return new(this,statement);}
    internal void Execute(string sql){using var s=Prepare(sql);while(s.Step()){} }
    // SQLite's online backup API copies committed database pages, including data in a WAL.
    // Caller owns both connections and pins the source read transaction.
    internal void BackupTo(WindowsSqlite destination,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var backup=Native.sqlite3_backup_init(destination.db,"main",db,"main");
        if(backup==IntPtr.Zero)throw new IOException("Could not initialize SQLite backup.");
        int finish=0;
        try{
            while(true){token.ThrowIfCancellationRequested();int rc=Native.sqlite3_backup_step(backup,128);if(rc==101)break;if(rc!=0)destination.Check(rc);}
        }finally{finish=Native.sqlite3_backup_finish(backup);}
        destination.Check(finish);token.ThrowIfCancellationRequested();
    }
    // Cancellation registration is disposed before its owning connection. SQLite interrupt is thread-safe.
    internal CancellationTokenRegistration InterruptOnCancellation(CancellationToken token){
        token.ThrowIfCancellationRequested();return token.Register(()=>Native.sqlite3_interrupt(db));
    }
    internal void DisposeTransaction(){try{Execute("ROLLBACK");}catch(IOException){}}
    public void Dispose(){if(db!=IntPtr.Zero){Native.sqlite3_close_v2(db);db=IntPtr.Zero;}}
    internal sealed class Statement : IDisposable
    {
        private readonly WindowsSqlite owner;private IntPtr handle;
        internal Statement(WindowsSqlite owner,IntPtr handle){this.owner=owner;this.handle=handle;}
        internal void Text(int i,string value)=>owner.Check(Native.sqlite3_bind_text(handle,i,value,System.Text.Encoding.UTF8.GetByteCount(value),new IntPtr(-1)));
        internal void Number(int i,long value)=>owner.Check(Native.sqlite3_bind_int64(handle,i,value));
        internal bool Step(){int rc=Native.sqlite3_step(handle);if(rc==100)return true;if(rc==101)return false;owner.Check(rc);return false;}
        internal string ReadText(int i){var ptr=Native.sqlite3_column_text(handle,i);return ptr==IntPtr.Zero?"":Marshal.PtrToStringUTF8(ptr,Native.sqlite3_column_bytes(handle,i))??"";}
        internal long ReadNumber(int i)=>Native.sqlite3_column_int64(handle,i);
        internal void Reset(){owner.Check(Native.sqlite3_reset(handle));owner.Check(Native.sqlite3_clear_bindings(handle));}
        internal void Run(){if(Step())throw new IOException("Unexpected SQLite result row.");Reset();}
        public void Dispose(){if(handle!=IntPtr.Zero){Native.sqlite3_finalize(handle);handle=IntPtr.Zero;}}
    }
    private static class Native
    {
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr sqlite3_backup_init(IntPtr destination,[MarshalAs(UnmanagedType.LPUTF8Str)] string destinationName,IntPtr source,[MarshalAs(UnmanagedType.LPUTF8Str)] string sourceName);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_backup_step(IntPtr backup,int pages);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_backup_finish(IntPtr backup);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string path,out IntPtr db,int flags,IntPtr vfs);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_close_v2(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr sqlite3_errmsg(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern void sqlite3_interrupt(IntPtr db);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int length,out IntPtr statement,IntPtr tail);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_finalize(IntPtr statement);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_bind_text(IntPtr statement,int index,[MarshalAs(UnmanagedType.LPUTF8Str)] string value,int bytes,IntPtr destructor);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_bind_int64(IntPtr statement,int index,long value);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_step(IntPtr statement);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_reset(IntPtr statement);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_clear_bindings(IntPtr statement);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern IntPtr sqlite3_column_text(IntPtr statement,int index);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int sqlite3_column_bytes(IntPtr statement,int index);
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern long sqlite3_column_int64(IntPtr statement,int index);
    }
}
