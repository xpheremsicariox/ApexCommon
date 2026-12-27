# Public Release Gate

ApexCommon is intended to be safe to make public. Before flipping visibility:

1. History contains no tracked DLL/EXE/NUPKG, `libs/` folder, private key, token, webhook, or personal secret. CI rejects tracked DLLs/libs and project HintPaths.
2. RagePluginHook 1.124.0 and RAGENativeUI 1.9.3 are NuGet `PackageReference`s with `PrivateAssets=all` and runtime assets excluded. They are compile-time only and are not redistributed in the ApexCommon pack. RAGENativeUI is MIT-licensed; RagePluginHook remains under its authors' license and is supplied by the user's install.
3. LSPDFR is represented only by minimal clean-room signature source in `references/LspdfrReference`. No LSPDFR binary, decompiled code, or copied documentation is tracked or shipped; the real assembly is supplied by the user's LSPDFR install.
4. ApexCommon itself is MIT-licensed (`LICENSE`). Keep copyright/license notices intact.
5. Release pack contains only ApexCommon.dll, ApexCommon.xml, LICENSE, INSTALL.md, BUILD.txt, and SHA256SUMS.txt. Verify no RagePluginHook/LSPDFR/RAGENativeUI DLL is present.
6. Run CI green, verify the artifact contents, scan the full history for secrets/binaries, then flip visibility. Do not add a private reference asset that would need removal before going public.
