Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
ManifestDPIAware true
BrandingText "ChatRelay 0.1.1"
Name "ChatRelay"
OutFile "..\dist\ChatRelay-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\ChatRelay"
VIProductVersion "0.1.1.0"
VIAddVersionKey "ProductName" "ChatRelay"
VIAddVersionKey "ProductVersion" "0.1.1"
VIAddVersionKey "FileDescription" "ChatRelay for Windows x64"
VIAddVersionKey "FileVersion" "0.1.1"
VIAddVersionKey "LegalCopyright" "2026 ChatRelay contributors"
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChatRelay"
!define MUI_ICON "..\src\chat.ico"
!define MUI_UNICON "..\src\chat.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "$(WelcomeTitle)"
!define MUI_WELCOMEPAGE_TEXT "$(WelcomeCopy)"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(ReadyTitle)"
!define MUI_FINISHPAGE_TEXT "$(ReadyCopy)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\ChatRelay.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--open-client"
!define MUI_FINISHPAGE_RUN_TEXT "$(LaunchLabel)"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "SimpChinese"

LangString WelcomeTitle ${LANG_ENGLISH} "ChatRelay for Windows"
LangString WelcomeTitle ${LANG_SIMPCHINESE} "安装 ChatRelay 聊天中转窗"
LangString WelcomeCopy ${LANG_ENGLISH} "Preview conversations in the sidebar of the Windows Codex desktop app. Drag a chat to hand off a link or its Markdown text.$\r$\n$\r$\nThis companion runs separately and reads local history. It leaves the desktop app and its databases unchanged.$\r$\n$\r$\nInstalled for your Windows account only."
LangString WelcomeCopy ${LANG_SIMPCHINESE} "在 Windows 版 Codex 或 ChatGPT 左侧预览聊天，用两次拖动中转链接或 Markdown 正文。$\r$\n$\r$\n中转窗独立运行，只读本机记录，不改客户端或聊天数据库。$\r$\n$\r$\n仅安装到当前 Windows 用户，无需管理员权限。"
LangString ReadyTitle ${LANG_ENGLISH} "Ready to preview chats"
LangString ReadyTitle ${LANG_SIMPCHINESE} "可以开始预览聊天了"
LangString ReadyCopy ${LANG_ENGLISH} "Hover a chat title, then move into the bubble to scroll.$\r$\n$\r$\nTo change accounts, drag right, choose Markdown and wait. Switch accounts and drag into the composer. Review before sending. Links keep the original access rules.$\r$\n$\r$\nRight-click the tray icon for options."
LangString ReadyCopy ${LANG_SIMPCHINESE} "悬停左侧聊天标题，把鼠标移入气泡即可滚动翻看。$\r$\n$\r$\n跨账号传正文时，向右拖到 Markdown，等接收完成再切换账号。拖进目标输入框，核对后自己发送。深度链接沿用原来的访问权限。$\r$\n$\r$\n右键系统托盘里的蓝绿色双箭头可以更改设置。"
LangString LaunchLabel ${LANG_ENGLISH} "Start ChatRelay and open ChatGPT / Codex"
LangString LaunchLabel ${LANG_SIMPCHINESE} "启动 ChatRelay 并打开 ChatGPT 或 Codex"
LangString CoreTitle ${LANG_ENGLISH} "ChatRelay and Start menu shortcut"
LangString CoreTitle ${LANG_SIMPCHINESE} "ChatRelay 和开始菜单快捷方式"
LangString CoreHelp ${LANG_ENGLISH} "Per-user installation. You can remove it from Windows Settings."
LangString CoreHelp ${LANG_SIMPCHINESE} "仅为当前用户安装，可在 Windows 设置的应用列表中卸载。"
LangString StartupTitle ${LANG_ENGLISH} "Start quietly when I sign in"
LangString StartupTitle ${LANG_SIMPCHINESE} "登录 Windows 后在后台待命"
LangString StartupHelp ${LANG_ENGLISH} "Keep ChatRelay ready. This does not open ChatGPT at sign-in."
LangString StartupHelp ${LANG_SIMPCHINESE} "让中转窗随时可用，登录时不会自动打开 ChatGPT。"
LangString CloseFirst ${LANG_ENGLISH} "Choose Quit ChatRelay from the tray before continuing. A transfer may still be in progress."
LangString CloseFirst ${LANG_SIMPCHINESE} "请先完成手上的中转，右键托盘图标选择「退出中转窗」，再点重试。"
LangString Unsupported ${LANG_ENGLISH} "Use Windows 10 or 11, x64."
LangString Unsupported ${LANG_SIMPCHINESE} "需要 Windows 10 或 11 的 x64 系统。"
LangString Existing ${LANG_ENGLISH} "The destination contains an unrelated installation or a linked folder. No files were replaced."
LangString Existing ${LANG_SIMPCHINESE} "目标目录含其他文件或目录链接，已停止安装。"

!macro ValidateTarget
    SetShellVarContext current
    SetRegView 64
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_ICONSTOP|MB_OK "$(Unsupported)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\ChatRelay"
    System::Call 'kernel32::GetFileAttributesW(w "$INSTDIR") i.r0'
    ${If} $0 != -1
        IntOp $0 $0 & 0x400
        ${If} $0 != 0
            MessageBox MB_ICONSTOP|MB_OK "$(Existing)" /SD IDOK
            SetErrorLevel 3
            Abort
        ${EndIf}
    ${EndIf}
    retry:
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\ChatRelay.SingleInstance.v1") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(CloseFirst)" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 4
        Abort
    ${EndIf}
!macroend

Section "$(CoreTitle)" SecCore
    SectionIn RO
    SetOutPath "$INSTDIR"
    File "..\build\ChatRelay.exe"
    File "..\LICENSE"
    File "..\QUICKSTART.txt"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\ChatRelay.lnk" "$INSTDIR\ChatRelay.exe"
    WriteRegStr HKCU "${APPKEY}" "DisplayName" "ChatRelay"
    WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "0.1.1"
    WriteRegStr HKCU "${APPKEY}" "Publisher" "ChatRelay contributors"
    WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\ChatRelay.exe"
    WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${APPKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
SectionEnd

Section "$(StartupTitle)" SecStartup
    CreateShortcut "$SMSTARTUP\ChatRelay.lnk" "$INSTDIR\ChatRelay.exe"
SectionEnd

Section -Options
    ${IfNot} ${SectionIsSelected} ${SecStartup}
        Delete "$SMSTARTUP\ChatRelay.lnk"
    ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${SecCore} "$(CoreHelp)"
    !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "$(StartupHelp)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
    !insertmacro ValidateTarget
    ReadRegStr $1 HKCU "${APPKEY}" "InstallLocation"
    ${If} $1 == "$INSTDIR"
        ${IfNot} ${FileExists} "$SMSTARTUP\ChatRelay.lnk"
            !insertmacro UnselectSection ${SecStartup}
        ${EndIf}
    ${ElseIf} ${FileExists} "$INSTDIR\*.*"
    ${OrIf} ${FileExists} "$SMPROGRAMS\ChatRelay.lnk"
    ${OrIf} ${FileExists} "$SMSTARTUP\ChatRelay.lnk"
        MessageBox MB_ICONSTOP|MB_OK "$(Existing)" /SD IDOK
        SetErrorLevel 3
        Abort
    ${EndIf}
FunctionEnd

Function un.onInit
    !insertmacro ValidateTarget
    ReadRegStr $1 HKCU "${APPKEY}" "InstallLocation"
    ${If} $1 != "$INSTDIR"
        SetErrorLevel 3
        Abort
    ${EndIf}
FunctionEnd

Section "Uninstall"
    Delete "$SMSTARTUP\ChatRelay.lnk"
    Delete "$SMPROGRAMS\ChatRelay.lnk"
    Delete "$INSTDIR\ChatRelay.exe"
    Delete "$INSTDIR\LICENSE"
    Delete "$INSTDIR\QUICKSTART.txt"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKCU "${APPKEY}"
SectionEnd
