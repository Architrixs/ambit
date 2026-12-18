export default {
  title: 'Ambit',
  description: 'Interactive Region & Annotation Gallery for Avalonia',
  base: '/ambit/', // Subpath for GitHub Pages deployment
  appearance: false, // force light theme on first load
  themeConfig: {
    logo: '/ambit_icon.png',
    nav: [
      { text: 'Guide', link: '/guide/getting-started' },
      { text: 'API', link: '/api/' },
      { text: 'Live Demo', link: '/demo/index.html', target: '_blank' },
      { text: 'GitHub', link: 'https://github.com/architrixs/ambit' }
    ],
    sidebar: [
      {
        text: 'Introduction',
        items: [
          { text: 'What is Ambit?', link: '/guide/what-is-ambit' },
          { text: 'Getting Started', link: '/guide/getting-started' }
        ]
      },
      {
        text: 'Architecture',
        items: [
          { text: 'Core Logic & Math', link: '/guide/architecture-core' },
          { text: 'Rendering & UI', link: '/guide/architecture-rendering' }
        ]
      },
      {
        text: 'Shapes & Styling',
        items: [
          { text: 'Available Shapes', link: '/guide/shapes' },
          { text: 'Styling', link: '/guide/styling' },
          { text: 'Extras', link: '/guide/extras' }
        ]
      },
      {
        text: 'Advanced Topics',
        items: [
          { text: 'Events', link: '/guide/events' },
          { text: 'Undo and redo', link: '/guide/history' },
          { text: 'Extensibility', link: '/guide/extensibility' },
          { text: 'Serialization & DTOs', link: '/guide/serialization' },
          { text: 'GeoJSON import and export', link: '/guide/interop' }
        ]
      },
      {
        text: 'API reference',
        items: [
          { text: 'Overview', link: '/api/' },
          { text: 'Ambit.Core', link: '/api/core/Ambit' },
          { text: 'Ambit.Avalonia.Controls', link: '/api/avalonia/Ambit.Avalonia.Controls' },
          { text: 'Ambit.Avalonia.Rendering', link: '/api/avalonia/Ambit.Avalonia.Rendering' },
          { text: 'Ambit.Avalonia.Heatmaps', link: '/api/avalonia/Ambit.Avalonia.Heatmaps' }
        ]
      }
    ],
    footer: {
      message: 'Released under the MIT License.',
      copyright: 'Copyright © 2026'
    }
  }
}
