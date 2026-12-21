# Turf and weather preview

Draws the real turf look (Resources/Shaders/TurfLook.hlsl) and the real rain and snow (Precip.shader) in a browser, with the textures the game's own C# paints. For tuning without Unity; the lighting is a stand-in for URP's, so check the final look in WeatherCaptureTests.

1. Dump.cs calls the game's own painters (FieldPainter.Pixels, TurfMaps) and writes field_*.raw, blades.raw and noise.raw. Outside Unity, Mathf and Color need small stand-ins (Tools/contact_preview/UnityShim.cs has some), because the real ones call into the engine.
2. `node shoot.js <folder with the raw files> <out folder> [shot names]` turns the HLSL into GLSL, renders the shots in Chromium and saves PNGs.
