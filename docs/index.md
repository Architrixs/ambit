---
layout: home

hero:
  name: Ambit
  text: Interactive Annotations for Avalonia
  tagline: Standalone, high-performance drawing controls and passive playback layers for C# desktop and web applications.
  image:
    src: /ambit_logo.png
    alt: Ambit
  actions:
    - theme: brand
      text: Get Started
      link: /guide/getting-started
    - theme: alt
      text: Live Web Demo
      link: /demo/index.html
      target: _blank

features:
  - title: Platform Agnostic Core
    details: Core math, hit-testing, and state machine are pure C# with 0 dependencies. Safe to run anywhere, fully testable.
  - title: Skia-Optimized Rendering
    details: Custom render operations built directly on Skia Sharp. Delivers allocation-free rendering in steady-state loop.
  - title: Open-Closed Extensibility
    details: Build custom region shapes or decoration icons externally, then register them at runtime without modifying the library.
  - title: Coordinate Mapping Correctness
    details: Seamless translation between normalized coordinate space and control pixel space, supporting pan, zoom, and aspect-fit.
---

![The Ambit editor: shapes, labels and a curved callout over a photo](/screenshots/editor.jpg)

<div class="shots">

![Marking up a PDF](/screenshots/documents.jpg)
![Zones and a heatmap over video](/screenshots/video.jpg)

</div>

<style>
.shots p { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; }
</style>

