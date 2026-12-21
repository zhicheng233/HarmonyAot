import { defineConfig } from 'vitepress'
import { withMermaid } from 'vitepress-plugin-mermaid'

export default withMermaid(
  defineConfig({
    base: '/',
    title: 'HarmonyAot',
    description:
      'Write familiar Harmony 2.x patches once — run live in Unity Editor & Desktop, and weave statically for IL2CPP at build time.',
    cleanUrls: true,
    lastUpdated: true,

    head: [
      ['link', { rel: 'icon', type: 'image/svg+xml', href: '/logo.svg' }],
      ['meta', { name: 'theme-color', content: '#5c7cfa' }],
      ['meta', { property: 'og:type', content: 'website' }],
      ['meta', { property: 'og:title', content: 'HarmonyAot' }],
      [
        'meta',
        {
          property: 'og:description',
          content:
            'Static build-time IL weaving for Harmony 2.x patches on Unity IL2CPP — zero runtime JIT or Reflection.Emit.'
        }
      ]
    ],

    themeConfig: {
      logo: '/logo.svg',
      search: {
        provider: 'local',
        options: {
          locales: {
            zh: {
              translations: {
                button: {
                  buttonText: '搜索文档',
                  buttonAriaLabel: '搜索文档'
                },
                modal: {
                  noResultsText: '无法找到相关结果',
                  resetButtonTitle: '清除查询条件',
                  footer: {
                    selectText: '选择',
                    navigateText: '切换',
                    closeText: '关闭'
                  }
                }
              }
            }
          }
        }
      },

      socialLinks: [
        { icon: 'github', link: 'https://github.com/zhicheng233/HarmonyAot' }
      ],

      footer: {
        message:
          'Released under the <a href="https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE" target="_blank" rel="noopener">Mozilla Public License 2.0 (MPL-2.0)</a>.',
        copyright: 'HarmonyAot — Harmony 2.x for Unity IL2CPP & Mono'
      }
    },

    locales: {
      root: {
        label: 'English',
        lang: 'en-US',
        title: 'HarmonyAot',
        description:
          'Write familiar Harmony 2.x patches once — run live in Unity Editor & Desktop, and weave statically for IL2CPP at build time.',
        themeConfig: {
          nav: [
            { text: 'Getting Started', link: '/en/getting-started' },
            { text: 'Patch & API Guide', link: '/en/user-guide' },
            { text: 'Developer Guide', link: '/en/developer-guide' },
            { text: 'Compatibility & CI', link: '/en/compatibility' }
          ],
          sidebar: [
            {
              text: 'Documentation',
              items: [
                { text: 'Getting Started', link: '/en/getting-started' },
                { text: 'Patch & API Guide', link: '/en/user-guide' },
                { text: 'Developer Guide', link: '/en/developer-guide' },
                { text: 'Compatibility & CI', link: '/en/compatibility' }
              ]
            }
          ],
          outline: {
            level: [2, 3],
            label: 'On this page'
          },
          editLink: {
            pattern: 'https://github.com/zhicheng233/HarmonyAot/tree/main/docs/en',
            text: 'View source docs on GitHub'
          }
        }
      },

      zh: {
        label: '简体中文',
        lang: 'zh-CN',
        link: '/zh/',
        title: 'HarmonyAot',
        description:
          '沿用熟悉的 Harmony 2.x 注解写法 —— Editor 与桌面端实时运行，IL2CPP 构建期自动静态织入。',
        themeConfig: {
          nav: [
            { text: '上手与集成', link: '/zh/getting-started' },
            { text: '补丁与 API 指南', link: '/zh/user-guide' },
            { text: '架构与二次开发', link: '/zh/developer-guide' },
            { text: '语法支持度与 CI', link: '/zh/compatibility' }
          ],
          sidebar: [
            {
              text: '文档目录',
              items: [
                { text: '上手与集成', link: '/zh/getting-started' },
                { text: '补丁与 API 指南', link: '/zh/user-guide' },
                { text: '架构与二次开发', link: '/zh/developer-guide' },
                { text: '语法支持度与 CI', link: '/zh/compatibility' }
              ]
            }
          ],
          outline: {
            level: [2, 3],
            label: '本页目录'
          },
          docFooter: {
            prev: '上一页',
            next: '下一页'
          },
          lastUpdated: {
            text: '最后更新于'
          },
          darkModeSwitchLabel: '外观',
          sidebarMenuLabel: '菜单',
          returnToTopLabel: '回到顶部',
          langMenuLabel: '切换语言',
          footer: {
            message:
              '基于 <a href="https://github.com/zhicheng233/HarmonyAot/blob/main/LICENSE" target="_blank" rel="noopener">Mozilla Public License 2.0（MPL-2.0）</a>协议开源。',
            copyright: 'HarmonyAot — 面向 Unity IL2CPP 与 Mono 的 Harmony 2.x 方案'
          },
          editLink: {
            pattern: 'https://github.com/zhicheng233/HarmonyAot/tree/main/docs/zh-CN',
            text: '在 GitHub 上查看文档源码'
          }
        }
      }
    },

    mermaid: {
      theme: 'default'
    },
    mermaidPlugin: {
      class: 'mermaid my-mermaid'
    }
  })
)
