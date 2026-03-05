# Target Dependency Graph — C++ vcxproj with Custom Targets

**Project:** `gst-inspect.vcxproj` (senstar-gstreamer-plugins)
**Source:** `msbuild (2).binlog` — evaluation index 5, project index 23125
**Total targets:** 579 declared, 153 executed
**Root target:** `Build`
**Custom NuGet packages:** `senstar.build` 3.0.49, `senstar.vcpkg` 2024.4.237

## Full Build Pipeline

```mermaid
graph TD
    %% ── Styling ──────────────────────────────────────────────
    classDef msbuild fill:#3498db,stroke:#2471a3,color:#fff
    classDef senstar fill:#e74c3c,stroke:#c0392b,color:#fff
    classDef vcpkg fill:#e67e22,stroke:#d35400,color:#fff
    classDef repo fill:#9b59b6,stroke:#7d3c98,color:#fff
    classDef phase fill:#2ecc71,stroke:#1fa34c,color:#fff,font-weight:bold
    classDef root fill:#1a1a2e,stroke:#e94560,color:#fff,font-weight:bold

    %% ══════════════════════════════════════════════════════════
    %% ROOT
    %% ══════════════════════════════════════════════════════════
    Build["🏗️ Build"]:::root

    %% ══════════════════════════════════════════════════════════
    %% BUILD DependsOnTargets (execution order)
    %% ══════════════════════════════════════════════════════════
    Build --> SetTelemetry["SetTelemetryEnvironmentVariables"]:::msbuild
    Build --> _PrepareForBuild["_PrepareForBuild"]:::msbuild
    Build --> ResolveReferences:::msbuild
    Build --> PrepareForBuild:::msbuild
    Build --> InitBuildStatus["InitializeBuildStatus"]:::msbuild
    Build --> BuildGenSrc["BuildGenerateSources"]:::phase
    Build --> BuildCompile["BuildCompile"]:::phase
    Build --> BuildLink["BuildLink"]:::phase
    Build --> AfterBuild:::msbuild
    Build --> IncrementalClean:::msbuild
    Build --> TlogCleanup:::msbuild
    Build --> FinalizeBuildStatus:::msbuild

    %% ══════════════════════════════════════════════════════════
    %% AfterTargets on Build (post-build hooks)
    %% ══════════════════════════════════════════════════════════
    InternalSign["🔐 InternalSign<br/><i>senstar.build - AfterBuildSigning</i>"]:::senstar -.->|AfterTargets=Build| Build

    %% InternalSign chain
    InternalSign --> Sign:::senstar
    Sign --> BeforeSign:::senstar
    BeforeSign --> GetFilesToSign["📝 GetFilesToSign<br/><i>senstar.build</i>"]:::senstar
    Sign --> ValidateSignParams["ValidateSignParameters"]:::senstar
    Sign --> CoreSign:::senstar
    Sign --> AfterSign:::senstar

    %% ══════════════════════════════════════════════════════════
    %% PREPARE FOR BUILD — with custom BeforeTargets
    %% ══════════════════════════════════════════════════════════
    PrepareForBuild --> CheckWinSDK["_CheckWindowsSDKInstalled"]:::msbuild
    PrepareForBuild --> GetFrameworkPaths:::msbuild
    PrepareForBuild --> GetRefAsmPaths["GetReferenceAssemblyPaths"]:::msbuild
    PrepareForBuild --> SetCABuildEnv["SetCABuildNativeEnvironmentVariables"]:::msbuild
    PrepareForBuild --> SetBuildDefaultEnv["SetBuildDefaultEnvironmentVariables"]:::msbuild
    PrepareForBuild --> GetResolvedWinMD:::msbuild

    %% CUSTOM: senstar.build & repo targets injected BEFORE PrepareForBuild
    ConfigGstJson["⚙️ ConfigureGStreamerGenerated<br/>JsonConfigPropertiesAndItems<br/><i>Directory.vcxproj.targets</i>"]:::repo -.->|BeforeTargets=PrepareForBuild| PrepareForBuild
    CopyAppIcon["🎨 CopyApplicationIcon<br/>AndResources<br/><i>senstar.build - AutoExeIcon</i>"]:::senstar -.->|BeforeTargets=PrepareForBuild| PrepareForBuild

    %% ConfigGstJson dependencies
    ConfigGstJson --> GstJsonCheckRefs["GStreamerGeneratedJson<br/>CheckProjectReferences"]:::repo
    ConfigGstJson --> SetGstJsonProps["SetGStreamerGeneratedJson<br/>PropertiesAndItems"]:::repo
    ConfigGstJson --> ForceIncludeGstEnv["ForceIncludeGStreamer<br/>EnvironmentHeader"]:::repo

    %% CopyAppIcon dependencies
    CopyAppIcon --> CopyAppIconFile["CopyApplicationIcon"]:::senstar
    CopyAppIcon --> CopyAppIconRes["CopyApplicationIcon<br/>ResourceFile"]:::senstar
    CopyAppIcon --> ResCompileAppIcon["ResourceCompileAppIcon"]:::senstar

    %% CUSTOM: senstar.build target AFTER PrepareForBuild
    AutoGenConfigJson["📄 AutoGenerateConfigJson<br/><i>senstar.build</i><br/>⏱ 402ms"]:::senstar -.->|AfterTargets=PrepareForBuild| PrepareForBuild

    %% ══════════════════════════════════════════════════════════
    %% RESOLVE REFERENCES
    %% ══════════════════════════════════════════════════════════
    ResolveReferences --> _PrepRefRes["_PrepareForReferenceResolution"]:::msbuild
    ResolveReferences --> BeforeResolveRefs["BeforeResolveReferences"]:::msbuild
    ResolveReferences --> AssignProjConfig["AssignProjectConfiguration"]:::msbuild
    ResolveReferences --> ResolveProjectRefs["ResolveProjectReferences<br/>⏱ 3.9s"]:::msbuild
    ResolveReferences --> ResolveAsmRefs["ResolveAssemblyReferences"]:::msbuild
    ResolveReferences --> AfterResolveRefs["AfterResolveReferences"]:::msbuild

    %% ResolveAssemblyReferences dependencies
    ResolveAsmRefs --> PrepareForBuild
    ResolveAsmRefs --> ResolveSDKRefs["ResolveSDKReferences"]:::msbuild
    ResolveAsmRefs --> ExpandSDKRefs["ExpandSDKReferences"]:::msbuild
    ResolveAsmRefs --> ResolveNuGet["ResolveNuGetPackageAssets"]:::msbuild

    %% ══════════════════════════════════════════════════════════
    %% PHASE 1: BUILD GENERATE SOURCES
    %% ══════════════════════════════════════════════════════════
    BuildGenSrc --> BuildGenSrcTraverse["BuildGenerate<br/>SourcesTraverse"]:::msbuild
    BuildGenSrc --> _BuildGenSrcAction["_BuildGenerate<br/>SourcesAction"]:::msbuild

    _BuildGenSrcAction --> PrepareForBuild
    _BuildGenSrcAction --> ResolveReferences
    _BuildGenSrcAction --> BeforeBuildGenSrc["BeforeBuildGenerateSources"]:::msbuild
    _BuildGenSrcAction --> PreBuildEvent:::msbuild
    _BuildGenSrcAction --> CustomBuild:::msbuild
    _BuildGenSrcAction --> _Xsd:::msbuild
    _BuildGenSrcAction --> _Midl:::msbuild
    _BuildGenSrcAction --> AfterBuildGenSrc["AfterBuildGenerateSources"]:::msbuild

    %% ══════════════════════════════════════════════════════════
    %% PHASE 2: BUILD COMPILE
    %% ══════════════════════════════════════════════════════════
    BuildCompile --> BuildCompileTraverse:::msbuild
    BuildCompile --> _BuildCompileAction:::msbuild

    _BuildCompileAction --> PrepareForBuild
    _BuildCompileAction --> ResolveReferences
    _BuildCompileAction --> _ClCompile:::msbuild
    _BuildCompileAction --> _ResourceCompile:::msbuild
    _BuildCompileAction --> AfterBuildCompileEvent:::msbuild

    %% _ClCompile chain
    _ClCompile --> BeforeClCompile:::msbuild
    _ClCompile --> ComputeRefCLInput["ComputeReferenceCLInput"]:::msbuild
    _ClCompile --> CompStdModules["ComputeStdModules<br/>CompileInputs"]:::msbuild
    _ClCompile --> FixupCLOpts["FixupCLCompileOptions"]:::msbuild
    _ClCompile --> SetModuleDeps["SetModuleDependencies"]:::msbuild
    _ClCompile --> ClCompile["ClCompile"]:::msbuild
    _ClCompile --> AfterClCompile:::msbuild

    %% CUSTOM: vcpkg injected BEFORE ClCompile
    VcpkgInstall["📦 VcpkgInstallManifest<br/>Dependencies<br/><i>senstar.vcpkg</i>"]:::vcpkg -.->|BeforeTargets=ClCompile| ClCompile
    VcpkgTriplet["VcpkgTripletSelection<br/><i>vcpkg system</i>"]:::vcpkg -.->|BeforeTargets=ClCompile| ClCompile

    %% VcpkgInstall dependencies (BeforeTargets on it)
    VcpkgCheckManifest["VcpkgCheckManifestRoot<br/><i>vcpkg system</i>"]:::vcpkg -.->|BeforeTargets| VcpkgInstall
    CallVcpkg["CallVcpkgInstallManifest<br/>Dependencies<br/><i>senstar.vcpkg</i>"]:::vcpkg -.->|BeforeTargets| VcpkgInstall

    %% CallVcpkg chain
    CallVcpkg --> VcpkgClearEnv["VcpkgClearEnvironment<br/><i>senstar.vcpkg</i>"]:::vcpkg
    CallVcpkg --> AddVcpkgOpts["AddVcpkgOptions<br/>ForInstall<br/><i>senstar.vcpkg</i>"]:::vcpkg
    CallVcpkg --> VcpkgGetAddlOpts["VcpkgGetAdditional<br/>InstallOptions<br/><i>senstar.vcpkg</i>"]:::vcpkg

    %% _ResourceCompile chain
    _ResourceCompile --> BeforeResCompile["BeforeResourceCompile"]:::msbuild
    _ResourceCompile --> MakeDirsResCompile["MakeDirsForResourceCompile"]:::msbuild
    _ResourceCompile --> ResourceCompile:::msbuild
    _ResourceCompile --> AfterResCompile["AfterResourceCompile"]:::msbuild

    %% CUSTOM: senstar.build auto-versioning injected BEFORE BeforeResourceCompile
    GenAddVersionRes["🔢 GenerateAndAdd<br/>VersionResourceFile<br/><i>senstar.build - AutoVcxprojVersioning</i>"]:::senstar -.->|BeforeTargets=BeforeResourceCompile| BeforeResCompile
    GenAddVersionRes --> GenerateVersionRes["GenerateVersionResourceFile"]:::senstar
    GenAddVersionRes --> AddVersionRes["AddVersionResourceFile"]:::senstar

    %% ══════════════════════════════════════════════════════════
    %% PHASE 3: BUILD LINK
    %% ══════════════════════════════════════════════════════════
    BuildLink --> BuildLinkTraverse:::msbuild
    BuildLink --> _BuildLinkAction:::msbuild

    _BuildLinkAction --> PrepareForBuild
    _BuildLinkAction --> ResolveReferences
    _BuildLinkAction --> ComputeLegacyManifest["ComputeLegacyManifest<br/>Embedding"]:::msbuild
    _BuildLinkAction --> _Link:::msbuild
    _BuildLinkAction --> RegisterOutput:::msbuild
    _BuildLinkAction --> _XdcMake:::msbuild
    _BuildLinkAction --> _BscMake:::msbuild
    _BuildLinkAction --> CreateRecipeFile:::msbuild
    _BuildLinkAction --> PrepareForRun:::msbuild
    _BuildLinkAction --> PostBuildEvent:::msbuild

    %% _Link chain
    _Link --> BeforeLink:::msbuild
    _Link --> ComputeRCGenLink["ComputeRCGenerated<br/>LinkInputs"]:::msbuild
    _Link --> ComputeCLGenLink["ComputeCLGenerated<br/>LinkInputs"]:::msbuild
    _Link --> ComputeRefLinkInputs["ComputeReference<br/>LinkInputs"]:::msbuild
    _Link --> PreLinkEvent:::msbuild
    _Link --> Link["Link<br/>⏱ 273ms"]:::msbuild
    _Link --> AfterLink:::msbuild

    %% CUSTOM: vcpkg AppLocalFromInstalled before RegisterOutput
    AppLocal["📋 AppLocalFromInstalled<br/><i>vcpkg system</i><br/>⏱ 730ms"]:::vcpkg -.->|BeforeTargets=RegisterOutput| RegisterOutput

    %% ══════════════════════════════════════════════════════════
    %% AFTER BUILD — Repo custom targets
    %% ══════════════════════════════════════════════════════════
    CopyIncludeSDK["📁 CopyIncludeToSDK<br/><i>Directory.vcxproj.targets</i>"]:::repo -.->|AfterTargets=AfterBuild| AfterBuild
    CopyIncludeSDK --> FilterSDKItems["FilterSDKItems"]:::repo
    CopyIncludeSDK --> CopyIncludeCore["CopyIncludeToSDKCore"]:::repo
```

## Legend

| Color | Source | Count | Examples |
|-------|--------|-------|---------|
| ⬛ Dark | Root Build target | 1 | `Build` |
| 🟢 Green | Build phase labels | 3 | `BuildGenerateSources`, `BuildCompile`, `BuildLink` |
| 🔵 Blue | MSBuild / MSVC built-in | ~130 | `ClCompile`, `Link`, `ResolveReferences` |
| 🔴 Red | `senstar.build` NuGet | 13 | `AutoGenerateConfigJson`, `GetFilesToSign`, versioning |
| 🟠 Orange | `senstar.vcpkg` / vcpkg system | 7 | `VcpkgInstallManifestDependencies`, `AppLocalFromInstalled` |
| 🟣 Purple | Repo `Directory.vcxproj.targets` | 6 | `ConfigureGStreamer...`, `CopyIncludeToSDK` |

**Solid arrows** (`-->`) = `DependsOnTargets` (must run before)
**Dashed arrows** (`-.->`) = `BeforeTargets` / `AfterTargets` (injected ordering)

## Custom Target Injection Points

### 1. `senstar.build` NuGet (3.0.49) — 4 injection points

| Target | Injection | Source File | Purpose | Duration |
|--------|-----------|-------------|---------|----------|
| `ConfigureGStreamerGeneratedJsonConfigPropertiesAndItems` | **Before** `PrepareForBuild` | `Directory.vcxproj.targets` | Sets up GStreamer JSON config props, force-includes env header | — |
| `CopyApplicationIconAndResources` | **Before** `PrepareForBuild` | `AutoExeIcon\Build.vcxproj.targets` | Copies & compiles application icon into RC | — |
| `AutoGenerateConfigJson` | **After** `PrepareForBuild` | `AutoGenerateConfigJson.targets` | Generates config JSON from project refs | **402ms** |
| `GenerateAndAddVersionResourceFile` | **Before** `BeforeResourceCompile` | `AutoVcxprojVersioning\Build.vcxproj.targets` | Auto-generates version .rc file | — |
| `CopyIncludeToSDK` | **After** `AfterBuild` | `Directory.vcxproj.targets` | Copies public headers to SDK output | — |
| `InternalSign` → `GetFilesToSign` | **After** `Build` | `AfterBuildSigning.targets` | Code signing of build outputs | — |

### 2. `senstar.vcpkg` NuGet (2024.4.237) — 1 injection point

| Target | Injection | Source File | Purpose | Duration |
|--------|-----------|-------------|---------|----------|
| `VcpkgInstallManifestDependencies` | **Before** `ClCompile` | `senstar.vcpkg\tools\vcpkg.targets` | Restores vcpkg packages before compile | — |
| → `VcpkgClearEnvironment` | sub-target | | Clears 18 env vars for clean state | 8ms |
| → `AddVcpkgOptionsForInstall` | sub-target | | Adds custom install flags | — |

### 3. vcpkg system (C:\branches\vcpkg) — 2 injection points

| Target | Injection | Source File | Purpose | Duration |
|--------|-----------|-------------|---------|----------|
| `VcpkgTripletSelection` | **Before** `ClCompile` | `vcpkg\scripts\buildsystems\msbuild\vcpkg.targets` | Selects platform triplet | — |
| `AppLocalFromInstalled` | **Before** `RegisterOutput` | same | Copies native DLLs to output dir | **730ms** |

## Timing Hotspots

| Target | Duration | Phase |
|--------|----------|-------|
| `ResolveProjectReferences` | **3,892ms** | Resolve |
| `AppLocalFromInstalled` (vcpkg) | **730ms** | Link |
| `AutoGenerateConfigJson` (senstar.build) | **402ms** | Prepare |
| `Link` | **273ms** | Link |
| `ResourceCompile` | **125ms** | Compile |
| Total build | **5,595ms** | — |

> The first 3 hotspots account for **90%** of the build time. `ResolveProjectReferences` alone is **70%** — this is waiting for the dependency (`senstar-gstreamer-env`) to build first.
