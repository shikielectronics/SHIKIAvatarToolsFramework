# SHIKI Avatar Tools Framework

SHIKI™ Avatar Tools の各ツール（Avatar Transmute、Avatar Dynamics Optimizer など）が共通で使う、Unity Editor 向けの基盤パッケージです。単体ではメニューやウィンドウを追加しません。各ツールの依存パッケージとして、VCC が自動で導入します。
The shared foundation package for SHIKI™ Avatar Tools. It adds no menus or windows by itself, and VCC installs it automatically as a dependency. (English summary below.)

> **β版（1.0.0-beta.2）です。**

## 内容

- **デザインシステム**：UI Toolkit 用の色・余白・角丸・文字サイズのトークン（ダーク / ライト）と、共通の USS（`Editor/Styles/`）
- **コンポーネント**：
  - アプリの枠・サイドバー
  - ボタン・入力欄・表・通知・ダイアログ
  - アバター表示チップ
  - 背景・枠線のアニメーション
- **アイコン**：SVG アイコンの読み込みと描画（`Editor/Icons/`）
- **アニメーション**：UI 要素のトゥイーン
- **共通設定**：言語（日本語・英語・簡体字・繁体字・韓国語）、テーマ、パネルの基盤

## 動作環境

- Unity 2022.3（検証環境 2022.3.22f1）
- 依存パッケージなし

## 導入

通常は、Avatar Transmute または Avatar Dynamics Optimizer を VCC で追加すると、自動で導入されます。VPM リポジトリは `https://shikielectronics.github.io/vpm-repository/vpm.json` です。β版は Settings → Packages → Show Pre-Release Packages を有効にすると表示されます。

## ライセンス

[MIT License](LICENSE.md) © 2026 zukki

同梱のアイコンには、それぞれのライセンスが適用されます。

- [Lucide](https://lucide.dev/)（ISC License）：[ライセンス](Editor/Icons/licenses/LICENSE-Lucide.txt)
- Keyline Icons（MIT License）：[ライセンス](Editor/Icons/licenses/LICENSE-KeylineIcons.txt)

## English

**SHIKI Avatar Tools Framework** provides the shared UI Toolkit foundation used by SHIKI Avatar Tools:

- design tokens and USS styles
- components
- SVG icons
- tweens
- language and theme settings

It is installed automatically as a dependency of Avatar Transmute and Avatar Dynamics Optimizer.

- **Requirements:** Unity 2022.3.
- **License:** MIT. The bundled icons are under ISC (Lucide) and MIT (Keyline Icons).
