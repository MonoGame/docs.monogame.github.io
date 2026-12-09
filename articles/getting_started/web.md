---
title: Build a MonoGame game for the web
description: Create, publish, and preview a MonoGame WebGL2 project.
---

This guide walks you through creating a MonoGame Web project, publishing it, and previewing it in a browser. You write your game in C# with MonoGame, then publish it as web files that run in the browser using [WebAssembly](https://webassembly.org/) and [WebGL2](https://www.khronos.org/webgl/). Unlike a desktop game, the published game is a website: its files must be served over HTTP for the browser to load them.

> [!WARNING]
> Web games can run much slower in development than they do after publishing. Use a Release publish when checking performance. See [Run and debug](#run-and-debug) for more detail.

> [!IMPORTANT]
> Publishing a web game uses Native AOT and trimming. These can affect features such as runtime reflection and dynamically generated code, including in third-party libraries. See [Browser Performance](web_platform.md#browser-performance) for details.


## Requirements

- The .NET 10 SDK.
- The .NET `wasm-tools` workload.
- The MonoGame C# templates, including the MonoGame Empty Game template.
- A browser with WebAssembly and WebGL2 support.

For help installing the MonoGame templates, see [Install the MonoGame templates](../tutorials/getting_started/01_setting_up_your_os/index.md#install-the-monogame-templates).

Install the WebAssembly workload with the .NET 10 SDK:

```sh
dotnet workload install wasm-tools
```

> [!NOTE]
> Install the workload once for your SDK environment; you do not need to install it again for each project.

## Create a Web project

Create a project with the **MonoGame Empty Game** template, selecting both the desktop GL4 and WebGL2 platforms:

```sh
dotnet new monogame -n MyGame -P gl4 web
cd MyGame
dotnet build
```

The template puts your game logic in shared source files and creates a separate project for each platform. Use the GL4 project for day-to-day development and C# breakpoint debugging, then publish the WebGL2 project for the browser. This gives you a conventional desktop debugging workflow while keeping WebGL2 as a target.

> [!TIP]
> If you already have a game and want to create a separate Web application project alongside it, run `dotnet new mgweb -o MyWebGame` from your solution directory. This creates a standalone project; it does not add a WebGL2 platform to your existing project or automatically share its game code. See [Content Builder setup](content_pipeline/content_builder/setup.md) for connecting a Content Builder project.

## Run and debug

To debug the game, select the DesktopGL4 project in your IDE and start a debugging session (for example, press F5 in VS Code or Visual Studio). This attaches the debugger, so breakpoints in the shared game code can be hit. The Empty Game template includes platform launch configurations for VS Code; in Visual Studio, set the DesktopGL4 project as the startup project.

To run the desktop game from a terminal without attaching a debugger, use:

```sh
dotnet run --project Platforms/DesktopGL4
```

To check the WebGL2 project in a browser during development, run it from the solution directory:

```sh
dotnet run --project Platforms/WebGL2
```
The .NET WebAssembly SDK serves the project locally and prints the address to open in a browser. 

> [!NOTE]
> Browser-based C# debugging requires additional browser debugging setup; for the straightforward breakpoint workflow, use the desktop project.

> [!WARNING]
> Without AOT, .NET code runs in the browser using an IL interpreter with partial JIT support, informally known as the Jiterpreter. This can make Web games run slower, especially when they do CPU intensive work. AOT compiles the code directly to WebAssembly for faster execution, at the cost of a larger download. The Web project template applies AOT during a Release publish. Use the published output to check performance. See Microsoft's [AOT compilation documentation](https://learn.microsoft.com/en-us/aspnet/core/blazor/webassembly-build-tools-and-aot?view=aspnetcore-11.0#ahead-of-time-aot-compilation) and MonoGame's [browser performance guidance](web_platform.md#browser-performance) for details.

## Publish and Preview

From the solution directory, publish a Release build of the WebGL2 project:

```sh
dotnet publish Platforms/WebGL2 -c Release -o publish
```

The published site is in `publish/wwwroot`. Serve these files with a web server to run the game. Opening `index.html` directly from your file system will not work.

> [!TIP]
> Download the [serve.cs script](/downloads/serve.cs) to preview published games locally. Save it outside your game project directory so project builds do not include it and publishing does not overwrite it. For example, place it in a `tools` folder next to your project, then run this command from your project directory:
>
> ```sh
> dotnet run ../tools/serve.cs -- --directory publish/wwwroot
> ```
>
> Open [http://localhost:8000](http://localhost:8000) in your browser. Press Ctrl+C in the terminal to stop the server.
>
> **Note: This script is for local testing and should not be used for production use cases. When self hosting, you should use an established web server.**

## Deploy your game

To make your game available online, upload the **contents** of `publish/wwwroot` to a static web host. Keep the files and folders together in their existing structure, with `index.html` at the site root. The host serves these files directly; it does not need .NET installed. See [Serving the Published Files](web_platform.md#serving-the-published-files) for hosting details.

### GitHub Pages

1. Copy the contents of `publish/wwwroot` to the root of a publishing branch in your GitHub repository, such as `gh-pages`.
2. Add an empty `.nojekyll` file next to `index.html`. This bypasses Jekyll so GitHub Pages serves directories such as `_framework/` and `_monogame/` as published.
3. Commit and push the publishing branch. In the repository's **Settings > Pages**, select **Deploy from a branch**, choose your publishing branch and **/(root)**, then save.
4. After deployment finishes, select **Visit site** in the Pages settings. Keep URLs relative to the game page so assets load when the site is served under the repository name.

See [GitHub Pages publishing from a branch](https://docs.github.com/en/pages/getting-started-with-github-pages/configuring-a-publishing-source-for-your-github-pages-site#publishing-from-a-branch) and [creating a GitHub Pages site](https://docs.github.com/en/pages/getting-started-with-github-pages/creating-a-github-pages-site#static-site-generators).

### itch.io

1. ZIP the contents of `publish/wwwroot`. Put `index.html` at the root of the archive, alongside `_framework/`, `_monogame/`, and the game content.
2. Create or edit a project on itch.io. Set **Kind of Game** to **HTML Game** and upload the ZIP.
3. Set the viewport size or choose fullscreen launch in **Embed options**. Save the project and preview the game on its itch.io page to check that it loads and fits the embedded viewport.

See [Uploading HTML5 games on itch.io](https://itch.io/docs/creators/html5).
