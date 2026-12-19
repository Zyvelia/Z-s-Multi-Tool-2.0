using ZConversion;
static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
var basic=new Options("PNG",320,240,80,0,0,12,"100:80:4:6",true,90);
var filters=ConversionEngine.VisualFilters(basic);
Check(filters.SequenceEqual(new[]{"crop=100:80:4:6","transpose=clock","scale=320:240:force_original_aspect_ratio=decrease"}),"filter order");
var video=basic with {Mode="MP4 / H.264",Rotation=0,Crop=""};
foreach(var pair in new[]{("Software (x264)","libx264"),("NVIDIA NVENC","h264_nvenc"),("Intel QSV","h264_qsv"),("AMD AMF","h264_amf")}){var command=ConversionEngine.Arguments(new[]{"file.mp4"},video with{Encoder=pair.Item1},"output.mp4");Check(command.Contains(pair.Item2)&&command.Contains("-n"),"encoder / overwrite policy");}
try{ConversionEngine.Validate(basic with{Rotation=45});throw new Exception("Invalid rotation accepted");}catch(ArgumentException){}
try{ConversionEngine.Validate(basic with{Encoder="NVIDIA NVENC"});throw new Exception("Invalid image encoder accepted");}catch(ArgumentException){}
var progress=ConversionProgress.Create(20,2,100);Check(progress.Percent==20&&progress.Remaining==40,"progress math");Check(ConversionProgress.Create(100,1,100).Percent==99,"not complete before commit");Check(ConversionProgress.Create(20,0,null).Percent==null&&ConversionProgress.Create(20,0,100).Remaining==null,"unknown estimates");
Console.WriteLine("PASS: conversion filters, encoder argument selection, validation, progress calculation.");

var edited=basic with{Brightness=.2,Contrast=1.4,Saturation=.8,FlipH=true,Filter="Sharpen"};
var enhanced=ConversionEngine.VisualFilters(edited);Check(enhanced.Contains("hflip")&&enhanced.Contains("eq=brightness=0.2:contrast=1.4:saturation=0.8")&&enhanced.Contains("unsharp=5:5:0.7:5:5:0"),"advanced filters");
Check(ConversionEngine.Arguments(new[]{"file.mp4"},video with{AudioTrack=2},"out.mp4").Contains("0:a:2"),"audio selection");
Check(ConversionEngine.Arguments(new[]{"file.mp4"},video with{Mode="GIF animation",GifColors=64},"out.gif").Any(x=>x.Contains("palettegen=max_colors=64")),"GIF palette");
foreach(var invalid in new[]{basic with{Brightness=double.NaN},basic with{Filter="invalid"},basic with{SheetColumns=9},basic with{GifColors=3},basic with{AudioTrack=-1}}){try{ConversionEngine.Validate(invalid);throw new Exception("Invalid option accepted");}catch(ArgumentException){}}
Console.WriteLine("PASS: advanced filters, audio selection, GIF palette and option bounds.");
