---
name: 3d-spatial-assets
description: Auto-use for 3D assets, Three.js/R3F/WebGL, GLTF/GLB/STL/STEP/CAD, Blender bpy, or GLSL/WGSL shaders: Opus 5.6 geometry & multi-angle render QA.
---

# 3D Spatial Assets, Shaders & CAD Pipeline (Opus 5.6 Edition)

Activate automatically whenever the project or prompt involves 3D models (`.glb`, `.gltf`, `.obj`, `.fbx`, `.stl`, `.3mf`, `.step`, `.scad`, `.blend`), `three` / `@react-three/fiber` / WebGL / WebGPU, procedural geometry, Blender (`bpy` / Blender MCP), CAD/3D printing, or custom shaders (`.glsl`, `.wgsl`, `.hlsl`).

## 1. Opus 5.6 Direct Execution & Token Discipline
- **Author 3D math directly on Opus 5.6:** Vertex/normal/UV coordinates, CSG/CAD tolerances, transformation matrices, procedural mesh scripts, and custom shaders are exempt from the 2nd-file `coder` lock — write critical 3D geometry and shader math directly on **Opus 5.6** rather than delegating spatial math to subagents.
- **Never full-read ASCII meshes:** Do NOT `Read` full `.obj`, `.gltf`, `.stl`, or `.step` coordinate dumps into context. Inspect mesh hierarchy, bounds, vertex/triangle counts, animations, and materials via CLI/scripts (`npx @gltf-transform/cli inspect model.glb`, `trimesh`, or Blender headless `bpy` summary).

## 2. Deterministic 3D Generation Workflow
1. **Choose the right generator for the target:**
   - **Web / Game Runtime (`.glb` / Three.js / R3F):** Build hierarchical procedural groups or clean `BufferGeometry` / Blender `bpy` scripts exporting binary `.glb` (glTF 2.0, `1 unit = 1 meter`, `+Y up`, `-Z forward`, pivot at ground contact `y = 0` or logical joint pivot).
   - **CAD / Mechanical / 3D Printing (`.stl` / `.3mf` / `.step`):** Use parametric code (`CadQuery` / `build123d` / `OpenSCAD` / `manifold3d`) with explicit millimeter constants, wall-thickness minimums, and boolean clearance tolerances (`0.15–0.25 mm`). Never guess raw triangle soup for mechanical parts.
   - **Interactive Preview / Artifact:** When an interactive 3D viewer or `3D Build` is helpful, expose an OrbitControls viewer or time-parameterized `window.renderAt(t)` hook so frames and angles can be deterministically inspected.
2. **Enforce clean topology & PBR defaults:**
   - Ensure consistent outward face normals (counter-clockwise winding; avoid `DoubleSide` hacks to hide inverted normals), non-degenerate UVs, reasonable polycount budgets, and physically based `MeshStandardMaterial` / `MeshPhysicalMaterial` (`roughness`, `metalness`, proper tone mapping & environment lighting).

## 3. Mandatory Multi-Angle Visual QA Loop (Opus 5.6 Spatial Vision)
Never claim a 3D asset, shader, or scene looks right from code alone:
1. Render **at least 3–4 diagnostic camera views** (`front`, `right-side`, `top`, and `3/4 isometric`, plus wireframe/normal pass if debugging topology) to `.png` files (via headless browser/Playwright, Three.js canvas snapshot, Blender `bpy --background`, or OpenSCAD PNG export).
2. Inspect all `.png` renders **directly with Opus 5.6 `Read`** (images are 100% exempt from hook file-count limits).
3. Check for floating/intersecting parts, inverted normals/black faces, broken scale/aspect ratio, Z-fighting, missing shadows, or clipped framing — fix geometry in code and re-render until visually verified.

## 4. On-Demand Technical References (Read Only What Matches Your Stack)
- Plain `three.js` scene, camera, `WebGLRenderer`/`WebGPURenderer`, resize & render loop: [references/threejs-scene-setup.md](references/threejs-scene-setup.md)
- PBR materials, lights, shadows, HDR/IBL environment & tone mapping: [references/threejs-materials-lighting.md](references/threejs-materials-lighting.md)
- Loading/optimizing `.gltf`/`.glb`, DRACO/Meshopt/KTX2, `AnimationMixer` & `SkeletonUtils`: [references/threejs-gltf-loading.md](references/threejs-gltf-loading.md)
- Cross-engine `GLSL` / `HLSL` / `WGSL` shader math (fresnel, outline, dissolve, UV spaces, precision): [references/shader-programming.md](references/shader-programming.md)
