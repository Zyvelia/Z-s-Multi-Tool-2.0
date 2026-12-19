using ZEmulator;
using System.Text.Json;
static void Check(bool condition,string name){if(!condition)throw new Exception(name);Console.WriteLine("PASS: "+name);}
var green=ArtworkCatalog.Candidates("Pocket Monsters - Midori (Japan) (SGB Enhanced).gb",ArtworkCatalog.Box);
Check(green.Count==2,"exact and technical variant");
Check(green.All(u=>u.Scheme=="https"&&u.Host=="thumbnails.libretro.com"&&Uri.UnescapeDataString(u.AbsolutePath).Contains("(Japan)")),"fixed provider and region preserved");
Check(Uri.UnescapeDataString(green[0].AbsolutePath)=="/Nintendo - Game Boy/Named_Boxarts/Pocket Monsters - Midori (Japan) (SGB Enhanced).png","exact filename first");
Check(Uri.UnescapeDataString(green[1].AbsolutePath).EndsWith("Midori (Japan).png"),"technical fallback");
var gba=ArtworkCatalog.Candidates("Pokemon - FireRed Version (USA, Europe) (Rev 1).gba",ArtworkCatalog.Snap);
Check(gba.Count==2&&gba.All(x=>Uri.UnescapeDataString(x.AbsolutePath).Contains("Nintendo - Game Boy Advance/Named_Snaps/")),"GBA gameplay images");
Check(ArtworkCatalog.Candidates("Pokémon - Gold Version (USA, Europe) (SGB Enhanced) (GB Compatible).gbc",ArtworkCatalog.Title).Any(x=>Uri.UnescapeDataString(x.AbsolutePath).Contains("Pokemon - Gold Version (USA, Europe).png")),"GBC spelling and revision variants");
Check(ArtworkCatalog.CleanTitle("Pokemon - Blue Version (USA, Europe) (SGB Enhanced).gb")=="Pokemon - Blue Version","optional clean display name");
try{ArtworkCatalog.Candidates("test.gb","../other");throw new Exception("Invalid kind accepted");}catch(ArgumentException){}
Check(!JsonSerializer.Deserialize<LibraryData>("{\"Engine\":\"\",\"Games\":[]}")!.AutoArtwork,"legacy library defaults to no network");
Console.WriteLine("Artwork catalog tests passed.");

foreach(var (rom,system) in new[]{("Game (USA).nes","Nintendo - Nintendo Entertainment System"),("Game (Japan).sfc","Nintendo - Super Nintendo Entertainment System"),("Game (Europe).gen","Sega - Mega Drive - Genesis")}){
 Check(Uri.UnescapeDataString(ArtworkCatalog.Candidates(rom,ArtworkCatalog.Box)[0].AbsolutePath).StartsWith("/"+system+"/Named_Boxarts/"),"correct artwork system: "+system);
}
