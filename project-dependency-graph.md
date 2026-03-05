# Project Dependency Graph

**Source:** `msbuild (2).binlog` — 89 projects, max dependency depth: 4

```mermaid
graph TD
    %% ── Styling ──────────────────────────────────────────────
    classDef lib fill:#4a90d9,stroke:#2c5f8a,color:#fff
    classDef plugin fill:#e67e22,stroke:#a35a14,color:#fff
    classDef test fill:#27ae60,stroke:#1a7a42,color:#fff
    classDef tool fill:#8e44ad,stroke:#6a2d82,color:#fff
    classDef thirdparty fill:#7f8c8d,stroke:#566566,color:#fff
    classDef csharp fill:#2ecc71,stroke:#1fa34c,color:#fff

    %% ══════════════════════════════════════════════════════════
    %% LIBRARIES (core shared components)
    %% ══════════════════════════════════════════════════════════
    env["senstar-gstreamer-env"]:::lib
    utils["senstar-gstreamer-utils"]:::lib
    log["senstar-gstreamer-log"]:::lib
    metadata["senstar-metadata"]:::lib
    multisensor["senstar-multisensor"]:::lib
    signalling["senstar-signalling"]:::lib
    blur["senstar-blur"]:::lib
    decLayout["senstar-decoration-layout"]:::lib
    digitalptz["senstar-digitalptz"]:::lib
    direct2d["senstar-direct2d"]:::lib
    objTrack["senstar-object-track"]:::lib
    footage["senstar-footage"]:::lib
    shmem["senstar-shmem"]:::lib
    glDrawing["senstar-gl-drawing"]:::lib
    glContext["senstar-gl-context"]:::lib
    sdf["senstar-sdf"]:::lib
    coreMedia["senstar-core-media"]:::lib
    logging["Logging"]:::lib

    %% Fiber sub-libraries
    fiberFormat["senstar-fiber-format"]:::lib
    fiberWindow["senstar-fiber-window"]:::lib
    fiberSpectrum["senstar-fiber-spectrum"]:::lib
    fiberVis["senstar-fiber-visualization"]:::lib
    fiberAudio["senstar-fiber-audio"]:::lib

    %% XField sub-libraries
    xfieldParsing["senstar-xfield-parsing"]:::lib
    xfieldPostproc["senstar-xfield-postproc"]:::lib
    xfieldPreproc["senstar-xfield-preproc"]:::lib
    xfieldSensormeta["senstar-xfield-sensormeta"]:::lib
    xfieldVis["senstar-xfield-visualizer"]:::lib

    %% ══════════════════════════════════════════════════════════
    %% PLUGINS (GStreamer plugins)
    %% ══════════════════════════════════════════════════════════
    d3d11["gst-senstar-d3d11"]:::plugin
    rtp["gst-senstar-rtp"]:::plugin
    onnx["gst-senstar-onnx"]:::plugin
    debug["gst-senstar-debug"]:::plugin
    bins["gst-senstar-bins"]:::plugin
    meta["gst-senstar-meta"]:::plugin
    fiber["gst-senstar-fiber"]:::plugin
    shmemPlugin["gst-senstar-shmem"]:::plugin
    footagePlugin["gst-senstar-footage"]:::plugin
    codecs["gst-senstar-codecs"]:::plugin
    analytics["gst-senstar-analytics"]:::plugin
    xfield["gst-senstar-xfield"]:::plugin
    aira["gst-senstar-aira"]:::plugin
    glPlugin["GstSenstarGL"]:::plugin

    %% ══════════════════════════════════════════════════════════
    %% TOOLS
    %% ══════════════════════════════════════════════════════════
    inspect["gst-inspect"]:::tool
    launch["gst-launch"]:::tool
    readmeta["senstar-multisensor-readmeta"]:::tool
    stress["stress_test"]:::tool

    %% ══════════════════════════════════════════════════════════
    %% TESTS
    %% ══════════════════════════════════════════════════════════
    tFootage["test_footage"]:::test
    tSenstarRtp["test_senstar_rtp"]:::test
    tDecrender["test_decrender"]:::test
    tDecdec["test_decdec"]:::test
    tDecLayoutUnit["decoration-layout-unit-tests"]:::test
    tPipelines["test_pipelines"]:::test
    tMultisensor["test_multisensor"]:::test
    tMeta["test_meta"]:::test
    tPipelineCtrl["test_pipeline_control"]:::test
    tGstEnv["test_gstreamer_env"]:::test
    tBlur["senstar-blur-test"]:::test
    tDewarp["test_dewarp_decorations"]:::test
    tShmem["test_shmem"]:::test
    tFiberaggUnit["test_fiberagg_unit"]:::test
    tFiberagg["test_fiberagg"]:::test
    tFiberdemux["test_fiberdemux_unit"]:::test
    tFiberPeakEngine["test_fiberagg_peak_engine"]:::test
    tFiberPeakLatch["test_fiberplot_peak_latch"]:::test
    tFiberCaps["test_fiberplot_caps"]:::test
    tFiberPeakLine["test_fiberagg_peak_line_element"]:::test
    tFiberspectrum["test_fiberspectrum"]:::test
    tWaterfallS16["test_waterfall_s16_ingestion"]:::test
    tFiberaggpeaks["test_fiberaggpeaks"]:::test
    tFiberplaylist["test_fiberplaylistsrc"]:::test
    tXfieldParsing["test_xfield_parsing"]:::test
    tXfieldPostproc["test_xfield_postproc"]:::test
    tXfieldPreproc["test_xfield_preproc"]:::test
    tVisualDraw["test_visual_draw_api"]:::test
    tLayoutMgr["test_layout_manager"]:::test
    tScrollTex["test_scrolling_texture"]:::test
    tColorbar["test_colorbar_renderer"]:::test
    tAxis["test_axis_renderer"]:::test
    tHeatmap["test_heatmap_renderer"]:::test
    tSurface3d["test_surface3d_renderer"]:::test
    tWaterfall["test_waterfall_renderer"]:::test
    tSpectrogram["test_spectrogram_renderer"]:::test
    tPeakLine["test_peak_line_renderer"]:::test
    tGLOverlay["TestGLOverlayPipeline"]:::test
    tCameraPipeline["test_camera_pipeline"]:::test

    %% ══════════════════════════════════════════════════════════
    %% C# PROJECTS
    %% ══════════════════════════════════════════════════════════
    sga["Senstar.GStreamer.App"]:::csharp
    tSGA["test_SGA"]:::csharp

    %% ══════════════════════════════════════════════════════════
    %% 3RD-PARTY
    %% ══════════════════════════════════════════════════════════
    tracy["TracyClient"]:::thirdparty
    rcu["rcu_ptr"]:::thirdparty

    %% ══════════════════════════════════════════════════════════
    %% DEPENDENCY EDGES — Lib → Lib
    %% ══════════════════════════════════════════════════════════
    metadata --> multisensor
    decLayout --> objTrack
    direct2d --> decLayout
    glDrawing --> tracy
    xfieldSensormeta --> metadata
    xfieldVis --> xfieldSensormeta
    xfieldVis --> glDrawing

    %% ══════════════════════════════════════════════════════════
    %% DEPENDENCY EDGES — Plugin → Lib
    %% ══════════════════════════════════════════════════════════
    d3d11 --> blur
    d3d11 --> decLayout
    d3d11 --> digitalptz
    d3d11 --> direct2d
    d3d11 --> metadata
    d3d11 --> multisensor
    d3d11 --> signalling
    d3d11 --> bins
    d3d11 --> meta

    bins --> utils
    bins --> metadata
    bins --> signalling

    meta --> metadata
    meta --> multisensor

    debug --> metadata

    fiber --> fiberFormat
    fiber --> fiberWindow
    fiber --> fiberSpectrum
    fiber --> fiberVis
    fiber --> fiberAudio

    xfield --> metadata
    xfield --> xfieldParsing
    xfield --> xfieldPostproc
    xfield --> xfieldPreproc

    shmemPlugin --> shmem
    footagePlugin --> footage

    glPlugin --> glDrawing
    glPlugin --> sdf
    glPlugin --> tracy

    %% ══════════════════════════════════════════════════════════
    %% DEPENDENCY EDGES — Tool → Lib
    %% ══════════════════════════════════════════════════════════
    inspect --> env
    launch --> env
    readmeta --> multisensor

    %% ══════════════════════════════════════════════════════════
    %% DEPENDENCY EDGES — Test → Lib / Plugin
    %% ══════════════════════════════════════════════════════════
    tFootage --> footage
    tFootage --> env
    tSenstarRtp --> env
    tSenstarRtp --> rtp
    tDecrender --> direct2d
    tDecLayoutUnit --> decLayout
    tMultisensor --> multisensor
    tMeta --> env
    tPipelineCtrl --> env
    tPipelineCtrl --> log
    tGstEnv --> env
    tBlur --> blur
    tDewarp --> digitalptz
    tShmem --> shmem

    tFiberaggUnit --> env
    tFiberaggUnit --> fiber
    tFiberagg --> env
    tFiberdemux --> env
    tFiberdemux --> fiber
    tFiberCaps --> env
    tFiberPeakLine --> env
    tFiberPeakLine --> fiber
    tFiberspectrum --> env
    tFiberspectrum --> fiber
    tFiberaggpeaks --> env
    tFiberaggpeaks --> fiber
    tFiberplaylist --> env
    tFiberplaylist --> fiberFormat
    tFiberplaylist --> fiber
    tWaterfallS16 --> fiberVis
    tWaterfallS16 --> tracy

    tXfieldParsing --> env
    tXfieldParsing --> metadata
    tXfieldParsing --> xfieldParsing
    tXfieldPostproc --> xfieldPostproc
    tXfieldPreproc --> xfieldPreproc

    tVisualDraw --> tracy
    tVisualDraw --> env
    tLayoutMgr --> env
    tLayoutMgr --> tracy
    tLayoutMgr --> fiberVis
    tScrollTex --> env
    tScrollTex --> tracy
    tColorbar --> env
    tColorbar --> tracy
    tColorbar --> fiberVis
    tAxis --> env
    tAxis --> tracy
    tAxis --> fiberVis
    tHeatmap --> env
    tHeatmap --> tracy
    tHeatmap --> fiberVis
    tSurface3d --> env
    tSurface3d --> tracy
    tSurface3d --> fiberVis
    tWaterfall --> env
    tWaterfall --> tracy
    tWaterfall --> fiberVis
    tSpectrogram --> env
    tSpectrogram --> tracy
    tSpectrogram --> fiberVis
    tPeakLine --> env
    tPeakLine --> tracy
    tPeakLine --> fiberVis
    tGLOverlay --> env
    tCameraPipeline --> tracy
    tCameraPipeline --> logging
    tCameraPipeline --> env
    tCameraPipeline --> xfieldVis

    %% ══════════════════════════════════════════════════════════
    %% DEPENDENCY EDGES — C# Projects
    %% ══════════════════════════════════════════════════════════
    sga --> env
    sga --> log
    sga --> utils
    tSGA --> sga
```

## Legend

| Color | Category | Count |
|-------|----------|-------|
| 🔵 Blue | Libraries (lib/) | 24 |
| 🟠 Orange | Plugins (GStreamer elements) | 14 |
| 🟢 Green | Tests | 39 |
| 🟣 Purple | Tools | 4 |
| 🌿 Bright Green | C# Projects | 2 |
| ⚫ Gray | 3rd-Party | 2 |
| — | Standalone (no deps) | 4 |

## Key Statistics

| Metric | Value |
|--------|-------|
| Total Projects | 89 |
| Max Dependency Depth | 4 |
| Most Referenced | `senstar-gstreamer-env` (29 dependents) |
| Second Most Referenced | `TracyClient` (14 dependents) |
| Third Most Referenced | `senstar-fiber-visualization` (10 dependents) |
| Most Complex Plugin | `gst-senstar-d3d11` (9 direct deps, depth 3) |
| Standalone Projects | `gst-senstar-aira`, `gst-senstar-onnx`, `gst-senstar-codecs`, `gst-senstar-analytics`, `rcu_ptr`, `senstar-gl-context`, `senstar-core-media`, `stress_test`, `test_decdec`, `test_pipelines`, `test_fiberagg_peak_engine`, `test_fiberplot_peak_latch` |

## Hub Projects (highest fan-in)

1. **senstar-gstreamer-env** — Foundation dependency for 29 projects (tests, tools, C# app)
2. **TracyClient** — Profiling library used by 14 projects (GL tests, plugins)
3. **senstar-fiber-visualization** — Used by 10 GL integration tests + fiber plugin
4. **senstar-metadata** — Core metadata lib, 7 dependents across plugins/libs
5. **senstar-multisensor** — 5 dependents (d3d11, metadata, meta, readmeta, test)

## Deepest Dependency Chain (depth 4)

```
test_camera_pipeline
  └─ senstar-xfield-visualizer
       ├─ senstar-xfield-sensormeta
       │    └─ senstar-metadata
       │         └─ senstar-multisensor
       └─ senstar-gl-drawing
            └─ TracyClient
```
