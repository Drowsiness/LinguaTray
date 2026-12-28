# 简译（LinguaTray）

面向 Windows 的轻量中英翻译助手。启动后常驻通知区域；点击托盘图标或按 `Control+Alt+T` 打开翻译窗口。可启用选词小图标、开机启动和多个在线翻译来源。

## 功能

- 后台托盘运行，单实例；关闭窗口会收回托盘。
- 全局快捷键呼出窗口；快捷键、开机启动和选词图标均可在设置中调整。
- 支持浅色和深色主题，设置会保存在本机；程序窗口与托盘使用简译图标。
- 通过 Windows UI Automation 读取选区；按 Ctrl+C 时短暂读取剪贴板纯文本作为补充，不保存剪贴板内容。部分应用不开放选区时，也可以用快捷键后手动粘贴。
- 自动识别中英方向，启用的来源并行翻译，结果分来源显示；可复制译文或用 Edge 搜索原文。
- 支持彩云、百度、有道、DeepL、Microsoft Translator 和 Google Cloud Translation。
- API 密钥保存在当前 Windows 用户配置下，并使用 DPAPI 加密；默认不保存翻译历史。

## 启动和发布

面向 Windows 桌面，建议 Windows 11，并需要 .NET 10 Desktop Runtime。开发时运行：

```powershell
dotnet run --project .\LinguaTray.csproj
```

生成 Windows x64 运行目录：

```powershell
dotnet publish .\LinguaTray.csproj -c Release -r win-x64 --self-contained false -o .\release\app
```

首次打开后，点击托盘图标进入窗口，齿轮按钮可配置来源。当前运行包依赖电脑已安装 .NET 10 Desktop Runtime。

## 配置翻译来源

在“设置 → 翻译来源”中启用服务并填写自己的凭证。单次翻译只会发送给已启用且已配置的服务；各服务账号可能有额度或费用。

- [彩云翻译 API](https://docs.caiyunapp.com/lingocloud-api/index.html)：填 API Token。彩云小译应用账号与 API Token 是分开的。
- [百度通用文本翻译 API](https://fanyi-api.baidu.com/access/0/1)：填 APP ID 和密钥；标准版与高级版使用相同接口，超额计费按百度平台规则执行。
- [有道文本翻译 API](https://ai.youdao.com/DOCSIRMA/html/trans/faq/undefined/index.html)：填应用 ID 和应用密钥。
- [DeepL API](https://developers.deepl.com/docs/getting-started/auth)：填 API 密钥；免费密钥由 `:fx` 后缀识别。
- [Microsoft Translator](https://learn.microsoft.com/en-us/azure/ai-services/translator/text-translation/how-to/use-rest-api)：填服务密钥；区域按资源类型填写，单服务全局资源可以留空。
- [Google Cloud Translation v2](https://docs.cloud.google.com/translate/docs/reference/rest/v2/translate)：填 Google Cloud 项目的 API 密钥，并在项目中启用 Cloud Translation API。API 密钥可用于 Basic v2 接口，项目配额和计费由 Google Cloud 管理。

## 选词说明

选词图标依赖目标程序向 Windows 暴露文本选区。若目标程序使用画布绘字、权限级别更高或没有提供 UI Automation 文本接口，图标可能不会出现；快捷键和手动输入仍可使用。程序空闲时不轮询剪贴板或请求翻译服务。

词典音标、发音、例句等能力尚未接入；有道词典 API 目前需要单独申请权限。
