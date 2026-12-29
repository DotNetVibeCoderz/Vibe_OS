# 3D graphics (G3)

Buitenzorg apps draw 3D scenes through two managed libraries on top of one
kernel API:

| Layer | Where | What |
|---|---|---|
| `Buitenzorg.Three` | `/disk/BZTHREE.DLL` | Game-oriented scene graph modeled on [ThreeNet](../../../Vibe_Graphics/ThreeNet) 0.14–0.16 / three.js: `Scene`, `Node`, `Geometry`, `Material` (Basic/Lambert/Phong/PBR/Toon), `Light` (Directional/Point/Spot/Hemisphere/Ambient), `Camera`, `PlanarReflection`, `ProceduralInstancer`, `Decal`, `WaterSurface`, `ParticleSystem`, `TextureTools`, `Renderer` (shadows, reflections, sky, post-processing), raycasting |
| `Buitenzorg.GPU` | in `/disk/BZAPP.DLL` | WebGPU-style: adapter, device + queue, buffers, textures, pipelines, command encoders with render and compute passes (see [below](#buitenzorggpu-a-webgpu-style-api)) |
| `Buitenzorg.Graphics3D` | in `/disk/BZAPP.DLL` | Low level: `Device3D` (render context, clip plane, shadow pass, copy-to-texture, instanced draw, sky dome, post-process), `Mesh3D`, `Texture3D`, `Matrix4` (incl. `Reflection`), `Vector3`, `Lighting` |
| `GFX3D` syscall (56) | kernel `gfx3d.rs` | Fixed-point 16.16 vertex/shading stage (Gouraud, PBR GGX+Schlick, Toon, user clip plane, fog), shadow map pass & 3x3 PCF, bilinear sampling, instanced batching, procedural sky, fused post-process + one of two backends |

The kernel picks the backend per render context:

* **Host GPU (virgl)** when the machine has a virtio GPU with 3D (QEMU
  `virtio-gpu-gl`): rasterization, depth, texturing and blending run on the
  host's OpenGL through virglrenderer (`virtio/virgl.rs`).
* **Software rasterizer** everywhere else -- every architecture, the
  Raspberry Pi included (its V3D is detected and identified, but rendering on
  it is not implemented yet).

The results are the same; `Device3D.Backend` says which one draws.

## A scene in a few lines

```csharp
using Buitenzorg.Three;
using Vector3 = Buitenzorg.Graphics3D.Vector3;

var scene = new Scene { Background = 0x101820 };
var box = scene.AddMesh(Geometry.Box(1, 1, 1), Material.Phong(0xE3615A, 48));
box.Spin(1.2f);                                   // a behaviour, run by scene.Update(dt)
var sun = scene.AddLight(Light.Directional(0xFFFFFF, 0.8f));
sun.Position = new Vector3(3, 5, 4);
sun.LookAt(Vector3.Zero);                         // lights and cameras face -Z
var camera = scene.AddCamera(Camera.Perspective(0.9f), new Vector3(0, 1.5f, 4));
camera.LookAt(Vector3.Zero);

var renderer = new Renderer(480, 320);
scene.Update(0.016f);
renderer.Render(scene, camera);
renderer.PresentTo(window.Id, 0, 0);              // then window.Present()
```

In a `Buitenzorg.UI` app, draw from a control's `Render` with
`dc.Present3D(renderer.Device, Bounds.X, Bounds.Y)` -- see
`userland/clr-apps/MRuang` (Ruang 3D) and `userland/clr-apps/MBuah`
(Panen Buah 3D, a small game).

![Ruang 3D showcase with PBR, PCF shadows, planar reflections, procedural instancing, decals, sky dome, and post-processing](img/ruang-3d.png)

## What `Buitenzorg.Three` has

* **Geometry**: `Box`, `Plane` (XY, facing +Z; rotate -90 degrees about X for
  a floor), `Sphere`, `Cylinder`, `Cone`, `Torus`, `FromObj(text)` (Wavefront
  OBJ: v / vt / vn / f, fans, negative indices; normals computed when the
  file has none), `ComputeNormals`, `WithColor`, `Update`.
* **Material**: `Basic` (unlit), `Lambert`, `Phong` (`Shininess`,
  `Specular`), `Pbr(color, metallic, roughness)` (Schlick Fresnel + GGX +
  analytical sky/ground IBL), `Toon(color, bands)` (cel-shaded ramp),
  `Map` (a `Texture`), `LinearFilter` (2x2 bilinear filtering), `AlphaMode`
  (`Opaque`, `Mask`, `Blend`, `Additive`), `CullMode`, `Opacity` +
  `Transparent`, `CastShadow` / `ReceiveShadow`, `DepthBias`, `Wireframe`,
  `DoubleSided`, `DepthTest` / `DepthWrite`.
* **Texture & `TextureTools`**: `Checker`, `Grid`, `FromBmp(bytes)`, any
  `int[]` of 0xAARRGGBB (alpha 0 cuts the texel out), plus procedural game
  texture helpers (`TextureTools.MakeSeamless`, `Delight`, `HeightToNormal`,
  `RadialGlow`, `GardenRingDecal`, `KebunTurf`).
* **Light**: `Directional` (`CastShadow`, along the node's -Z), `Point`
  (`Range` fade), `Spot` (`InnerConeAngle`, `OuterConeAngle`, `Range`),
  `Hemisphere` (`Color` sky + `GroundColor` bounce), `Ambient`; up to 16 light
  slots per frame.
* **Camera**: `Perspective(fovY, near, far)`, `Orthographic(height, ...)`.
* **Scene**: `Background`, `AmbientColor/Intensity`, linear fog
  (`FogColor`, `FogStart`, `FogEnd`), `FindByName`, `Update(dt)`,
  `Raycast(ray)` / `RaycastFirst`, `AddPlanarReflector`,
  `AddProceduralInstances`, `AddDecal`.
* **Node**: `Position`, `EulerAngles` (Y, X, Z order), `Scale`, `Visible`,
  `Pickable`, `LookAt`, `Add` / `Remove`, `Updating` event, `Spin`.
* **Renderer & `RendererOptions`**: `Mobile` / `High` / `Ultra` quality
  presets controlling 8 render passes -- directional shadow map depth pass
  (3x3 PCF soft shadows), real-time planar reflections (Householder mirrored
  camera + world-space mirror clip plane + CW winding inversion + animated
  water ripples), procedural atmospheric sky dome (`SkyMode.Procedural`),
  frustum-culled opaque & procedurally instanced chunks, projective-UV planar
  reflector, back-to-front translucent/decal/additive pass, and native kernel
  post-processing (`SSAO`, `Bloom`, `ToneMapping` Reinhard/ACES/Filmic +
  `Exposure`, `Saturation`/`Contrast`, `ChromaticAberration`, `Vignette`,
  `FXAA`). Also `PresentTo`, `ReadPixel`, `Project`, `CreateCameraRay`, `Pick`.

## Game rendering pipeline (adopted from ThreeNet 0.14–0.16)

All new pipeline stages run in pure 16.16 fixed-point integer arithmetic inside
`kernel/bzkernel/src/gfx3d.rs` (zero runtime floats in Ring 0) and expose
high-level C# APIs in `Buitenzorg.Three`:

* **Real-time planar reflections (`PlanarReflection.cs`)**: attach
  `PlanarReflection.Horizontal(...)` or `PlanarReflection.PlaneZ(...)` via
  `scene.AddPlanarReflector(...)`. `Renderer` builds the Householder reflection
  matrix (`Matrix4.Reflection`), sets a world-space mirror clip plane
  (`GFX3D` `CLIP_PLANE`) so geometry behind the mirror never leaks, inverts
  triangle winding (`DrawFlags.FrontCw`), copies the mirrored color buffer
  zero-copy into a kernel texture with optional animated ripple distortion
  (`COPY_TO_TEX`), and overlays it with projective screen-space UVs.
* **Procedural GPU/kernel instancing (`ProceduralInstancing.cs`)**:
  `ProceduralInstancer` scatters meshes with `UniformRandom`,
  `StratifiedJitter`, Bridson `PoissonDisk` (guaranteed minimum spacing), or
  FBM `Clustered` distributions, supporting slope/height/density callbacks and
  spatial frustum-culled chunking. Each chunk submits all instance matrices +
  optional per-instance tint colors in a single `DRAW_INSTANCED` syscall.
* **Shadows, sky & post-processing (`RendererOptions`)**: toggle
  `RendererOptions.Mobile`, `RendererOptions.High`, or `RendererOptions.Ultra`
  to configure directional shadow maps (`SHADOW_SETUP` + 3x3 PCF), procedural
  sky dome (`CLEAR_SKY`), and the fused native post-processing pass
  (`POST_PROCESS`: SSAO, half-res bloom, ACES/Reinhard/Filmic tone mapping,
  color grading, chromatic aberration, vignette, and FXAA).
* **Decals, open water & particles (`GameEffects.cs`)**: `scene.AddDecal(...)`
  renders depth-biased surface decals; `WaterSurface` animates layered
  `OceanWave` Gerstner/sine swells with crest foam; `ParticleSystem` drives
  camera-facing billboards with additive glow blending (`DrawFlags.Additive`).

```csharp
var renderer = new Renderer(688, 426) { Options = RendererOptions.High };
var pond = scene.AddPlanarReflector(
    Geometry.Plane(6.8f, 3.0f, 12, 1),
    Material.Pbr(0x123338, metallic: 0.12f, roughness: 0.06f),
    PlanarReflection.PlaneZ(intensity: 0.86f, resolutionScale: 0.65f, distortion: 0.006f));
var opts = ProceduralScatterOptions.Default;
opts.Distribution = ScatterDistribution.PoissonDisk;
opts.MinSpacing = 0.74f;
scene.AddProceduralInstances(stoneGeo, stoneMat, opts, (x, z) => new ScatterSurface(-1f, Vector3.UnitY, 1f));
renderer.Render(scene, camera);
```

Conventions: right-handed, +Y up, radians, colors 0xRRGGBB; matrices are
row-major and multiply column vectors; counter-clockwise triangles face the
viewer.

## Trying it on a host GPU (virgl)

```powershell
.\scripts\setup-virgl.ps1     # once: kernel\target\qemu-gl = QEMU + Mesa EGL (llvmpipe)
$env:GALLIUM_DRIVER = "llvmpipe"
kernel\target\qemu-gl\qemu-system-x86_64.exe -L "C:\Program Files\qemu\share" `
    -drive format=raw,file=dist\buitenzorg-bios.img -m 1G -smp 2 `
    -device virtio-gpu-gl-pci -display egl-headless -serial stdio
```

The boot log then shows `[virgl] 3D context up ...` and
`MILESTONE: GFX3D VIRGL OK`; `run mruang` draws on the GPU. The shell
command `gfx3d` shows the backend and resource use; `gfx3d sw` / `gfx3d gpu`
switch new contexts between software and GPU. `smoke-test.ps1` runs the
`[virgl]` step when `kernel\target\qemu-gl` exists.

## Limits

* Shading (Lambert, Phong, PBR metallic-roughness, and Toon) is evaluated per
  vertex (Gouraud interpolation) in 16.16 fixed-point, while PCF shadow map
  lookup, 2x2 bilinear texture filtering (`FILTER_LINEAR`), additive/alpha
  blending, and the post-processing stack run per pixel.
* The kernel copies the picture into the window (`PRESENT`); with virgl the
  picture is read back from the GPU once per present.
* All 3D resources of all processes together are capped at 16 MiB of kernel
  memory (`gfx3d::BUDGET`).
* Raspberry Pi 4: V3D is powered on and identified (`MILESTONE: RPI4 V3D OK`
  on a board), rendering stays in software. `gpu v3d` in the Terminal runs
  the first GPU jobs (step 2a, verified on a Pi 4: 256x128 cleared in 23 us,
  every pixel right): V3D is powered through the SoC power manager, then its own MMU
  with a 4 MiB page table, then two render-only jobs on the control list
  executor -- a render control list that clears a 256x128 image and stores
  it to memory, read back pixel by pixel by the CPU and shown at the top
  right of the screen for 4 s (`MILESTONE: V3D RENDER OK`).
  Steps 2b-2d (**verified on a Pi 4**, 2026-11-20; 2e not yet): a binning job sorts the
  triangles into tile lists, the render job runs hand-assembled QPU shaders
  per tile (`scripts/v3d-shaders.py` -> `v3d_shaders.rs`), with colour per
  vertex, depth, textures, blending and wireframe. When gfx3d's self-test
  passes on V3D at boot (`MILESTONE: GFX3D NATIVE OK (V3D 4.2 ...)`), 3D apps
  on the Pi draw on the GPU; otherwise they stay in software. `gpu v3d` also
  runs three 3D checks (`MILESTONE: V3D 3D OK`), and `gpu on` / `gpu cpu`
  switch presenting the desktop through V3D. Limits: depth lives only in the
  tile buffer (a frame with more than 87,381 vertices is split and loses
  depth between the parts), no alpha test (texels with alpha 0 are drawn),
  textures are resampled to a power of two between 32 and 512.

## glTF models, physics and 3D sound

- `Gltf.LoadFile("/disk/POHON.GLB")` returns a `Node` tree for a glTF 2.0 model (`.glb`, or `.gltf` with
  embedded or neighbouring `.bin` buffers): nodes with translation / rotation / scale (or a matrix), every
  triangle primitive, normals (computed when missing), texture coordinates, vertex colors, and the base
  color, transparency and double-sidedness of materials. Not read: textures, skins, morph targets,
  animations, sparse or compressed data. `Gltf.LastError` says why a load failed.
- `PhysicsWorld` moves `RigidBody.Sphere(node, r)` / `RigidBody.Box(node, halfSize)` under gravity against
  `Plane`s, static boxes and each other, with restitution, friction and sleeping; `Collided` reports
  impacts. Bodies do not rotate from contacts.
- `Audio3D` (listener = the camera node) plays mono sounds at positions in the scene: equal-power panning
  and 1/distance attenuation, mixed into the program's mixer stream; call `Update()` every frame.

Ruang 3D uses all three: the tree model, and **J** drops fruit that bounce with a thud where they land.

## Buitenzorg.GPU: a WebGPU-style API

`Buitenzorg.GPU` (namespace in BZAPP.DLL, `Gpu.cs`) is for apps that want to
record GPU work the way WebGPU and Vulkan do: create buffers and pipelines
once, record a frame into a command buffer, submit it.

```csharp
using Buitenzorg.GPU;
using Buitenzorg.Graphics3D;

var adapter = GpuAdapter.Request();          // RenderBackend, ComputeBackend, ComputeOnGpu
var dev = adapter.RequestDevice();
var vb = dev.CreateBuffer(vertices, GpuBufferUsage.Vertex);   // 8 floats per vertex
var ib = dev.CreateIndexBuffer(indices);
var target = dev.CreateTexture(320, 240, GpuTextureUsage.RenderAttachment | GpuTextureUsage.CopySrc);
var lit = dev.CreateRenderPipeline(new GpuRenderPipelineDescriptor { Shading = GpuShading.Lambert });

var enc = dev.CreateCommandEncoder();
var pass = enc.BeginRenderPass(new GpuRenderPassDescriptor { ColorAttachment = target, ClearColor = 0x0E1F18 });
pass.SetPipeline(lit);
pass.SetVertexBuffer(vb);
pass.SetIndexBuffer(ib);
pass.SetBindGroup(new GpuBindGroup { Model = model, ViewProjection = vp, Lighting = light });
pass.Draw();
pass.End();

var cp = enc.BeginComputePass();               // y = W x
cp.SetPipeline(dev.CreateComputePipeline(GpuComputeKernel.MatVec));
cp.SetBindGroup(new GpuComputeBindGroup { A = w, B = x, Output = y, Rows = 32, Cols = 16 });
cp.Dispatch();
cp.End();

GpuStats stats = dev.Queue.Submit(enc.Finish());   // done when it returns
float[] result = y.Read();                         // y has MapRead usage
```

What runs it:

* **Render passes** go to the kernel's 3D path above (`GFX3D`): the native
  GPU backend where there is one (Intel render engine, V3D on the Pi 4,
  virgl in QEMU), else the kernel rasterizer. A vertex/index buffer pair is
  uploaded once and again only after a `WriteBuffer` (`GpuStats.Uploads`).
* **Compute passes** go to `COMPUTE_OP` (72): the GPU's compute backend (the
  V3D QPUs on a Pi 4) when the machine has one, else the program's own CPU --
  the kernel's CPU reference is slower than that, so it is used only with
  `GpuDeviceOptions.ForceDeviceCompute` (tests do that, to cover the path).
  Kernels: `MatVec`, `MatMul` (one matrix x vector per column, the matrix
  uploaded once), `Saxpy`, `Scale`; only the matrix products reach the GPU.
* The usage flags are checked (a draw from a buffer without `Vertex`, a read
  without `MapRead`, a copy without `CopySrc`/`CopyDst` throw), a pass must be
  `End()`ed before `Finish()`, and a command buffer runs once.

**Limits, said plainly:** pipelines are **fixed-function** (unlit / Lambert /
Phong, texture, blend, wireframe, culling, depth test and write) -- there are
no shader programs, so no WGSL or SPIR-V; the compute kernels are a fixed
set; one colour attachment per pass and no depth-only clear with
`LoadOp.Load`. Off the device the same code runs on the managed stand-ins
(software rasterizer, CPU loops).

The sample is **Lab GPU** (`run mgpu`, a tile in Managed Apps): a lit,
textured cube with orbiting copies drawn from the same buffers, a wireframe
ring, and a compute pass whose result is drawn as bars, one command buffer per
frame. Its self-test (24 checks: clears, colours, depth test on/off, culling,
upload caching, encoder rules, `MatVec` on the CPU and through `COMPUTE_OP`
against a reference, `MatMul`, `Saxpy`, copies, a demo frame) is part of the
boot's Managed list.
