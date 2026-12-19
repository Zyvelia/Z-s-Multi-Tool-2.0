from pathlib import Path
r=Path(__file__).resolve().parents[1]
s=(r/'Build_ZMods.ps1').read_text()
assert 'CreateEntryFromFile(' not in s
assert s.index("$archive.CreateEntry('manifest.json')") < s.index('$entry.LastWriteTime=') < s.index('$entry.Open()') < s.index('$writer.Write(')
assert s.index("$archive.CreateEntry(('payload/'+$f)") < s.index('$payloadEntry.LastWriteTime=') < s.index('$payloadEntry.Open()') < s.index('$source.CopyTo($destination)')
assert 'finally{$destination.Dispose()}' in s and 'finally{$source.Dispose()}' in s
assert s.index('}finally{$archive.Dispose()}') < s.index('Move-Item -LiteralPath $tmp')
assert (r/'tests/Test_ZMod_Archive.ps1').is_file()
print('PASS: archive metadata precedes stream writes; streams close before archive commit (static only).')
