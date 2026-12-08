using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace kraftvaerk.umbraco.headless.preview.Backend.PackageConstants;

public static class PreviewConstants
{
    public const string PackageName = "kraftvaerk.umbraco.headless.preview";
    public const string PreviewHtml = "<div id=\"preview-root\"><div id=\"frame-wrap\" data-mode=\"desktop\"><iframe id=\"preview-frame\" src=\"{0}\" title=\"Preview\"></iframe></div><div id=\"preview-toolbar\" role=\"toolbar\" aria-label=\"Preview device selector\"><button type=\"button\" class=\"btn\" data-mode=\"desktop\" aria-pressed=\"true\">Desktop</button><button type=\"button\" class=\"btn\" data-mode=\"tablet\">Tablet</button><button type=\"button\" class=\"btn\" data-mode=\"phone\">Phone</button></div></div><style>:root{--toolbar-h:64px;--bg:#0b0b0b;--btn-bg:#1a1a1a;--btn-hover:#2a2a2a;--btn-active:#3b82f6;--border:#262626;--radius:12px;--shadow:0 10px 30px rgba(0,0,0,.45),0 1px 0 rgba(255,255,255,.03) inset;--device-phone-w:375px;--device-phone-aspect-mult:2.167;--device-tablet-w:768px;--frame-bg:#111;--toolbar-pad:24px}html,body{height:100%;margin:0;padding:0;background:var(--bg)}#preview-root{min-height:100vh;padding:12px 12px calc(var(--toolbar-h) + 12px);box-sizing:border-box;background:var(--bg);display:flex;align-items:center;justify-content:center}#frame-wrap{position:relative;--device-w:100%;width:var(--device-w);max-width:100%;height:calc(100vh - var(--toolbar-h) - var(--toolbar-pad));margin-inline:auto;background:var(--frame-bg);border-radius:var(--radius);overflow:hidden;box-shadow:var(--shadow);border:1px solid var(--border);transition:width .35s cubic-bezier(.22,.61,.36,1),height .35s cubic-bezier(.22,.61,.36,1),margin .35s cubic-bezier(.22,.61,.36,1),box-shadow .2s ease;will-change:width,height,margin;transform:translateZ(0)}#frame-wrap[data-mode=desktop]{--device-w:100%}#frame-wrap[data-mode=tablet]{--device-w:var(--device-tablet-w)}#frame-wrap[data-mode=phone]{--device-w:var(--device-phone-w);--target-h:calc(var(--device-w) * var(--device-phone-aspect-mult));height:min(var(--target-h),calc(100vh - var(--toolbar-h) - var(--toolbar-pad)))}#preview-frame{display:block;width:100%;height:100%;border:0;background:#fff}#preview-toolbar{position:fixed;left:0;right:0;bottom:0;height:var(--toolbar-h);display:flex;align-items:center;justify-content:center;gap:10px;background:linear-gradient(180deg,rgba(0,0,0,0) 0%,rgba(0,0,0,.35) 12%),rgba(10,10,10,.85);backdrop-filter:blur(8px);border-top:1px solid var(--border);padding:10px 12px;box-sizing:border-box;z-index:1000}.btn{appearance:none;background:var(--btn-bg);color:#e5e7eb;border:1px solid var(--border);border-radius:999px;padding:10px 16px;font:500 14px/1 system-ui,-apple-system,Segoe UI,Roboto,Helvetica,Arial,\"Apple Color Emoji\",\"Segoe UI Emoji\";cursor:pointer;transition:background .15s ease,border-color .15s ease,color .15s ease,transform .05s ease;user-select:none}.btn:hover{background:var(--btn-hover)}.btn[aria-pressed=true]{background:rgba(59,130,246,.15);border-color:var(--btn-active);color:#cfe1ff}.btn:active{transform:translateY(1px)}</style><script>(function(){const e=document.getElementById(\"frame-wrap\"),t=document.getElementById(\"preview-toolbar\"),n=Array.from(t.querySelectorAll(\".btn\")),o=\"umbraco-preview-mode\",a=\"desktop\";function r(t){e.setAttribute(\"data-mode\",t),n.forEach((e=>e.setAttribute(\"aria-pressed\",String(e.dataset.mode===t))));try{localStorage.setItem(o,t)}catch(e){}}n.forEach((e=>{e.addEventListener(\"click\",(()=>r(e.dataset.mode)))}));let d=a;try{const e=localStorage.getItem(o);(\"desktop\"===e||\"tablet\"===e||\"phone\"===e)&&(d=e)}catch(e){}r(d),document.addEventListener(\"keydown\",(e=>{if([\"INPUT\",\"TEXTAREA\"].includes(e.target.tagName)||e.target.isContentEditable)return;const t=e.key.toLowerCase();\"d\"===t&&r(\"desktop\"),\"t\"===t&&r(\"tablet\"),\"p\"===t&&r(\"phone\")}))})();</script>";

    public const string UnauthorizedHtml = @"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'>
    <title>Authentication Required</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, 'Helvetica Neue', Arial, sans-serif;
            display: flex;
            justify-content: center;
            align-items: center;
            height: 100vh;
            margin: 0;
            background-color: #f5f5f5;
        }
        .message-container {
            text-align: center;
            padding: 40px;
            background: white;
            border-radius: 8px;
            box-shadow: 0 2px 8px rgba(0,0,0,0.1);
            max-width: 500px;
        }
        h1 {
            color: #333;
            font-size: 24px;
            margin-bottom: 16px;
        }
        p {
            color: #666;
            font-size: 16px;
            line-height: 1.5;
            margin-bottom: 24px;
        }
        .action-button {
            display: inline-block;
            padding: 12px 24px;
            background-color: #1b264f;
            color: white;
            text-decoration: none;
            border-radius: 4px;
            font-weight: 500;
            transition: background-color 0.2s;
        }
        .action-button:hover {
            background-color: #2d3a66;
        }
    </style>
</head>
<body>
    <div class='message-container'>
        <h1>Authentication Required</h1>
        <p>Your Umbraco backoffice session has expired. Please log in to the Umbraco backoffice to continue previewing content.</p>
        <a href='/umbraco' class='action-button'>Go to Umbraco Backoffice</a>
    </div>
</body>
</html>";
}