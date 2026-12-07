# Realistic Tree - Changelog

## Unity 6.6 compatibility and performance update

- Fixed the URP demo scene UI errors in Input System-only projects by replacing
  `StandaloneInputModule` with `InputSystemUIInputModule`.
- Added optimized URP and HDRP bark and leaf Shader Graphs. Trunk bending now
  uses a linear height-based sway; leaf wind variation affects vertices instead
  of rotating the leaf texture and alpha for every pixel.
- Preserved the original Shader Graphs and their Unity GUIDs in `Shader/Legacy`
  for existing projects and custom materials.
- Moved falling-leaf particle systems below tree prefab roots to improve
  compatibility with Unity Terrain's Paint Trees workflow.
- Restored all four renderer-populated LOD levels for Chestnut 6 and adjusted
  LOD transitions across the tree models for better forest performance.
- Reduced default import limits to 1024 px for tree leaves and 512 px for
  falling-leaf particles; the source images remain unchanged.
- Replaced the previous PDF with offline HTML documentation, including setup,
  shader controls, LOD data, and an optional link to ArborCraft.

All original 3D meshes are unchanged.
