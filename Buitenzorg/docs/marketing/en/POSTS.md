# Posts for the December harvest (29-36)

One post per image, ready to paste. The last line of each is the alt text for the image.
The Indonesian versions are in [`../id/POSTING.md`](../id/POSTING.md).

## Year-end harvest

![](29-december-harvest.png)

Year-end harvest in the garden. Seven new things grew in Buitenzorg OS this month: a store, containers, C# that runs 22 times faster, NuGet on the device, Mac disks, a choice of sound devices, and more of .NET.

One source tree, three kinds of processor: x86-64, ARM64 and RISC-V. We'll show them one by one.

github.com/DotNetVibeCoderz/Vibe_OS

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted tropical garden at sunrise with durian, cacao and baskets of fruit; seven green plant labels name the new features.

## The store is open

![](30-store.png)

The store is open. Pasar has apps, games, themes, wallpapers and AI models in one place.

Before you install, it tells you who made the app and what it may do. The list is signed and every file is checked, so a changed download is refused.

In the picture: Congklak, the traditional board game with seeds and holes.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted market stall with kites, paintings and batik; in front of it the Pasar window shows the game Congklak.

## Try it in a container first

![](31-containers.png)

Not sure about a program? Try it in a container first.

It gets its own copy of the system and cannot see your files. You decide how much memory and CPU it may use, and whether it reaches the network. Done? Throw the container away and nothing stays behind.

The picture shows one folder seen twice: 228 files outside, 165 inside.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted glass greenhouse on a stone base; inside it a file manager window lists 165 files, while a label outside says 228.

## 22 times faster C#

![](32-csharp-speed.png)

Four C# programs took 5,597 ms on December 21. Two days later: 248 ms.

Our runtime, RustCLR, used to compile only a few methods and interpret the rest. Now nearly every method becomes machine code while the program runs, on x86-64, ARM64 and RISC-V.

C, Rust and Zig are still faster, and the chart shows by how much. Run `langbench` to see your own numbers.

(i7-8650U, in QEMU with WHPX)

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted kingfisher dives towards two bar charts: C# from 5,597 to 248 milliseconds, and C# next to Zig, Rust and C.

## NuGet, no PC needed

![](33-nuget.png)

A .csproj, a NuGet package, no PC.

`csc` reads the project, downloads its packages from nuget.org, compiles with Microsoft's own Roslyn and runs the result, all inside Buitenzorg OS. Here it does that with Newtonsoft.Json.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted boat full of parcels at a garden jetty; above it a terminal downloads Newtonsoft.Json, compiles a project and prints JSON.

## Mac disks, readable

![](34-mac-disks.png)

Plug in a disk from a Mac and read it. Buitenzorg OS now opens APFS and HFS+, including files macOS compressed.

Mac disks are read only, so nothing on them changes. NTFS disks on USB can be read and written.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted herbarium cabinet with open drawers of leaves and butterflies; below it a terminal lists APFS, HFS+ and NTFS disks.

## Sound, where you want it

![](35-sound-devices.png)

Speaker, headphones or USB audio? Pick one in Settings and the song moves there at once.

You choose the microphone the same way, and the level meters show what is playing and what is heard.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted gamelan gong in a pavilion with ripples on the pond; next to it the Sound page in Settings with a moving level meter.

## More .NET inside

![](36-more-dotnet.png)

DataTable, LINQ to XML, dynamic, System.Text.Json: they now run in managed apps on Buitenzorg OS.

The data, XML and JSON parts are the .NET library's own code, so they behave the way you know. The program in the picture was compiled and run on the device itself.

#BuitenzorgOS #dotnet #rustlang #osdev

**Alt text:** A painted workbench with garden tools; below it a short C# program and the XML and JSON it prints.
