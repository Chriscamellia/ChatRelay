Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
ManifestDPIAware true
BrandingText "MewRelay for Codex 1.1.1"
Name "MewRelay for Codex"
OutFile "..\dist\MewRelay-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\MewRelay"
VIProductVersion "1.1.1.0"
VIAddVersionKey "ProductName" "MewRelay for Codex"
VIAddVersionKey "ProductVersion" "1.1.1"
VIAddVersionKey "FileDescription" "MewRelay for Codex · Windows x64"
VIAddVersionKey "FileVersion" "1.1.1"
VIAddVersionKey "LegalCopyright" "2026 MewRelay contributors"
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!include "FileFunc.nsh"
!include "Sections.nsh"
!ifdef SIGN_CMD
    !uninstfinalize '${SIGN_CMD} "%1"' = 0
!endif
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MewRelay"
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
!define MUI_FINISHPAGE_RUN "$INSTDIR\MewRelay.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--open-client"
!define MUI_FINISHPAGE_RUN_TEXT "$(LaunchLabel)"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "TradChinese"
!insertmacro MUI_LANGUAGE "Japanese"
!insertmacro MUI_LANGUAGE "Korean"

LangString WelcomeTitle ${LANG_ENGLISH} "MewRelay for Codex"
LangString WelcomeTitle ${LANG_SIMPCHINESE} "安装 MewRelay for Codex · 喵传"
LangString WelcomeCopy ${LANG_ENGLISH} "Preview conversations in the sidebar of the Windows Codex desktop app. Drag a chat to hand off a link or its Markdown text.$\r$\n$\r$\nThis companion runs separately and reads local history. It leaves the desktop app and its databases unchanged.$\r$\n$\r$\nInstalled for your Windows account only."
LangString WelcomeCopy ${LANG_SIMPCHINESE} "在 Windows 版 Codex 或 ChatGPT 左侧预览聊天，用两次拖动中转链接或 Markdown 正文。$\r$\n$\r$\n中转窗独立运行，只读本机记录，不改客户端或聊天数据库。$\r$\n$\r$\n仅安装到当前 Windows 用户，无需管理员权限。"
LangString ReadyTitle ${LANG_ENGLISH} "Ready to preview chats"
LangString ReadyTitle ${LANG_SIMPCHINESE} "可以开始预览聊天了"
LangString ReadyCopy ${LANG_ENGLISH} "Hover a chat title, then move into the bubble to scroll.$\r$\n$\r$\nTo change accounts, drag right, choose Markdown and wait. Switch accounts and drag into the composer. Review before sending. Links keep the original access rules.$\r$\n$\r$\nClick the tray icon for the control center. Right-click for shortcuts."
LangString ReadyCopy ${LANG_SIMPCHINESE} "悬停左侧聊天标题，把鼠标移入气泡即可滚动翻看。$\r$\n$\r$\n跨账号传正文时，向右拖到 Markdown，等接收完成再切换账号。拖进目标输入框，核对后自己发送。深度链接沿用原来的访问权限。$\r$\n$\r$\n单击托盘图标打开功能管理台，右键使用快捷项。"
LangString LaunchLabel ${LANG_ENGLISH} "Start MewRelay and open ChatGPT / Codex"
LangString LaunchLabel ${LANG_SIMPCHINESE} "启动 MewRelay 并打开 ChatGPT 或 Codex"
LangString CoreTitle ${LANG_ENGLISH} "MewRelay and Start menu shortcut"
LangString CoreTitle ${LANG_SIMPCHINESE} "MewRelay 和开始菜单快捷方式"
LangString CoreHelp ${LANG_ENGLISH} "Per-user installation. You can remove it from Windows Settings."
LangString CoreHelp ${LANG_SIMPCHINESE} "仅为当前用户安装，可在 Windows 设置的应用列表中卸载。"
LangString StartupTitle ${LANG_ENGLISH} "Start quietly when I sign in"
LangString StartupTitle ${LANG_SIMPCHINESE} "登录 Windows 后在后台待命"
LangString StartupHelp ${LANG_ENGLISH} "Keep MewRelay ready. This does not open ChatGPT at sign-in."
LangString StartupHelp ${LANG_SIMPCHINESE} "让中转窗随时可用，登录时不会自动打开 ChatGPT。"
LangString CloseFirst ${LANG_ENGLISH} "Choose Quit MewRelay from the tray before continuing. A transfer may still be in progress."
LangString CloseFirst ${LANG_SIMPCHINESE} "请先完成手上的中转，右键托盘图标选择「退出中转窗」，再点重试。"
LangString Unsupported ${LANG_ENGLISH} "Use Windows 10 or 11, x64."
LangString Unsupported ${LANG_SIMPCHINESE} "需要 Windows 10 或 11 的 x64 系统。"
LangString Existing ${LANG_ENGLISH} "The destination contains an unrelated installation or a linked folder. No files were replaced."
LangString Existing ${LANG_SIMPCHINESE} "目标目录含其他文件或目录链接，已停止安装。"

LangString DesktopTitle ${LANG_ENGLISH} "Desktop shortcut"
LangString DesktopTitle ${LANG_SIMPCHINESE} "创建桌面快捷方式"
LangString DesktopHelp ${LANG_ENGLISH} "Create a shortcut only. The application stays in your user account."
LangString DesktopHelp ${LANG_SIMPCHINESE} "只放置带玻璃图标的快捷方式。程序安装在用户应用目录。"

LangString WelcomeTitle ${LANG_TRADCHINESE} "安裝 MewRelay 聊天中轉窗"
LangString WelcomeTitle ${LANG_JAPANESE} "MewRelay をインストール"
LangString WelcomeTitle ${LANG_KOREAN} "MewRelay 설치"
LangString WelcomeCopy ${LANG_TRADCHINESE} "適用於 Windows 版 Codex 或 ChatGPT。懸停預覽進度，拖曳傳遞連結或 Markdown。只讀本機記錄，不會修改聊天資料庫。僅安裝到目前使用者。"
LangString WelcomeCopy ${LANG_JAPANESE} "Windows 版 Codex または ChatGPT のチャットをプレビューし、リンクや Markdown をドラッグで渡せます。ローカル履歴は読み取り専用です。現在の Windows ユーザーだけにインストールします。"
LangString WelcomeCopy ${LANG_KOREAN} "Windows용 Codex 또는 ChatGPT에서 대화를 미리 보고 링크 또는 Markdown을 드래그하세요. 로컬 기록은 읽기 전용입니다. 현재 Windows 사용자에게만 설치합니다."
LangString ReadyTitle ${LANG_TRADCHINESE} "現在可以預覽聊天了"
LangString ReadyTitle ${LANG_JAPANESE} "プレビューの準備ができました"
LangString ReadyTitle ${LANG_KOREAN} "대화 미리 보기 준비 완료"
LangString ReadyCopy ${LANG_TRADCHINESE} "懸停聊天標題即可預覽。跨帳號請拖到 Markdown，接收後再切換帳號並拖入輸入框，確認後自行傳送。連結不會改變存取權限。"
LangString ReadyCopy ${LANG_JAPANESE} "チャットにマウスを合わせてプレビューします。別のアカウントへは Markdown にドロップし、受信後に切り替えて入力欄へドラッグします。確認してから送信してください。リンクで権限は変わりません。"
LangString ReadyCopy ${LANG_KOREAN} "제목 위에 마우스를 올려 미리 보세요. 다른 계정으로 넘기려면 Markdown을 받은 후 계정을 전환하고 입력란으로 드래그하세요. 확인 후 직접 전송하세요. 링크는 권한을 변경하지 않습니다."
LangString LaunchLabel ${LANG_TRADCHINESE} "啟動 MewRelay 並開啟 ChatGPT 或 Codex"
LangString LaunchLabel ${LANG_JAPANESE} "MewRelay と ChatGPT または Codex を開く"
LangString LaunchLabel ${LANG_KOREAN} "MewRelay 및 ChatGPT 또는 Codex 열기"
LangString CoreTitle ${LANG_TRADCHINESE} "MewRelay 和開始功能表捷徑"
LangString CoreTitle ${LANG_JAPANESE} "MewRelay とスタートメニューのショートカット"
LangString CoreTitle ${LANG_KOREAN} "MewRelay 및 시작 메뉴 바로 가기"
LangString CoreHelp ${LANG_TRADCHINESE} "可在 Windows 設定中解除安裝。"
LangString CoreHelp ${LANG_JAPANESE} "Windows の設定からアンインストールできます。"
LangString CoreHelp ${LANG_KOREAN} "Windows 설정에서 제거할 수 있습니다."
LangString StartupTitle ${LANG_TRADCHINESE} "登入 Windows 後在背景待命"
LangString StartupTitle ${LANG_JAPANESE} "サインイン時にバックグラウンドで起動"
LangString StartupTitle ${LANG_KOREAN} "로그인 시 백그라운드에서 시작"
LangString StartupHelp ${LANG_TRADCHINESE} "不會在登入時自動開啟 ChatGPT。"
LangString StartupHelp ${LANG_JAPANESE} "サインイン時に ChatGPT は開きません。"
LangString StartupHelp ${LANG_KOREAN} "로그인 시 ChatGPT를 자동으로 열지 않습니다."
LangString CloseFirst ${LANG_TRADCHINESE} "請先在系統匣結束 MewRelay，然後重試。"
LangString CloseFirst ${LANG_JAPANESE} "転送を完了してトレイから MewRelay を終了し、再試行してください。"
LangString CloseFirst ${LANG_KOREAN} "진행 중인 전송을 마치고 트레이에서 MewRelay를 종료한 후 다시 시도하세요."
LangString Unsupported ${LANG_TRADCHINESE} "需要 Windows 10 或 11 x64。"
LangString Unsupported ${LANG_JAPANESE} "Windows 10 または 11 x64 が必要です。"
LangString Unsupported ${LANG_KOREAN} "Windows 10 또는 11 x64가 필요합니다."
LangString Existing ${LANG_TRADCHINESE} "目標包含其他檔案或連結。已停止安裝。"
LangString Existing ${LANG_JAPANESE} "既存のファイルまたはリンクがあるため中止しました。"
LangString Existing ${LANG_KOREAN} "기존 파일 또는 연결된 폴더가 있어 설치를 중단했습니다."
LangString DesktopTitle ${LANG_TRADCHINESE} "建立桌面捷徑"
LangString DesktopTitle ${LANG_JAPANESE} "デスクトップにショートカットを作成"
LangString DesktopTitle ${LANG_KOREAN} "바탕 화면 바로 가기 만들기"
LangString DesktopHelp ${LANG_TRADCHINESE} "桌面只放置捷徑。"
LangString DesktopHelp ${LANG_JAPANESE} "デスクトップにはショートカットのみを作成します。"
LangString DesktopHelp ${LANG_KOREAN} "바탕 화면에는 바로 가기만 만듭니다."

!include "Win\COM.nsh"
!define OLDKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ChatRelay"
!define OLDAPP "$LOCALAPPDATA\Programs\ChatRelay"
Var Legacy
Var Match

; Read the shortcut without resolving it, contacting its target or launching
; anything. Never move or remove a same-named link to a different program.
!macro LinkMatches Path Target
    StrCpy $Match 0
    ${If} ${FileExists} "${Path}"
        !insertmacro ComHlpr_CreateInProcInstance ${CLSID_ShellLink} ${IID_IShellLink} r5 ""
        ${If} $5 P<> 0
            ${IUnknown::QueryInterface} $5 '("${IID_IPersistFile}",.r6)'
            ${If} $6 P<> 0
                ${IPersistFile::Load} $6 '("${Path}",0).r7'
                ${If} $7 = 0
                    ${IShellLink::GetPath} $5 '(.r8,${NSIS_MAX_STRLEN},0,4).r7'
                    ${If} $7 = 0
                    ${AndIf} $8 == "${Target}"
                        StrCpy $Match 1
                    ${EndIf}
                ${EndIf}
                ${IUnknown::Release} $6 ""
            ${EndIf}
            ${IUnknown::Release} $5 ""
        ${EndIf}
    ${EndIf}
    ClearErrors
!macroend

!macro RemoveLink Path Target
    !insertmacro LinkMatches "${Path}" "${Target}"
    ${If} $Match == 1
        Delete "${Path}"
    ${EndIf}
!macroend

Function DetectChatRelay
    StrCpy $Legacy 0
    ReadRegStr $4 HKCU "${OLDKEY}" "InstallLocation"
    ${If} $4 != "${OLDAPP}"
        Return
    ${EndIf}
    ReadRegStr $4 HKCU "${OLDKEY}" "DisplayName"
    ${If} $4 != "ChatRelay"
        Return
    ${EndIf}
    ReadRegStr $4 HKCU "${OLDKEY}" "DisplayIcon"
    ${If} $4 != "${OLDAPP}\ChatRelay.exe"
        Return
    ${EndIf}
    System::Call 'kernel32::GetFileAttributesW(w "${OLDAPP}") i.r4'
    IntOp $4 $4 & 0x400
    ${If} $4 != 0
        Return
    ${EndIf}
    ${If} ${FileExists} "${OLDAPP}\ChatRelay.exe"
        StrCpy $Legacy 1
    ${EndIf}
FunctionEnd

Function FinishMigration
    ${If} $Legacy != 1
        Return
    ${EndIf}
    Call DetectChatRelay
    ${If} $Legacy != 1
        Return
    ${EndIf}
    !insertmacro RemoveLink "$SMSTARTUP\ChatRelay.lnk" "${OLDAPP}\ChatRelay.exe"
    !insertmacro RemoveLink "$SMPROGRAMS\ChatRelay.lnk" "${OLDAPP}\ChatRelay.exe"
    !insertmacro RemoveLink "$DESKTOP\ChatRelay.lnk" "${OLDAPP}\ChatRelay.exe"
    Delete "${OLDAPP}\ChatRelay.exe"
    Delete "${OLDAPP}\Uninstall.exe"
    Delete "${OLDAPP}\QUICKSTART.txt"
    Delete "${OLDAPP}\LICENSE"
    RMDir "${OLDAPP}"
    DeleteRegKey HKCU "${OLDKEY}"
    ClearErrors
FunctionEnd

Var AutoUpgrade
Var Retries
!macro ValidateTarget
    SetShellVarContext current
    SetRegView 64
    ${IfNot} ${RunningX64}
    ${OrIfNot} ${AtLeastWin10}
        MessageBox MB_ICONSTOP|MB_OK "$(Unsupported)" /SD IDOK
        SetErrorLevel 2
        Abort
    ${EndIf}
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\MewRelay"
    System::Call 'kernel32::GetFileAttributesW(w "$INSTDIR") i.r0'
    ${If} $0 != -1
        IntOp $0 $0 & 0x400
        ${If} $0 != 0
            MessageBox MB_ICONSTOP|MB_OK "$(Existing)" /SD IDOK
            SetErrorLevel 3
            Abort
        ${EndIf}
    ${EndIf}
    StrCpy $Retries 75
    retry:
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\ChatRelay.SingleInstance.v1") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        ${If} $AutoUpgrade == "1"
        ${AndIf} $Retries > 0
            IntOp $Retries $Retries - 1
            Sleep 200
            Goto retry
        ${EndIf}
        MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(CloseFirst)" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 4
        Abort
    ${EndIf}
!macroend

Section "$(CoreTitle)" SecCore
    SectionIn RO
    SetOutPath "$INSTDIR"
    File "..\build\MewRelay.exe"
    File "..\LICENSE"
    File "..\QUICKSTART.txt"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe"
    WriteRegStr HKCU "${APPKEY}" "DisplayName" "MewRelay for Codex"
    WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "1.1.1"
    WriteRegStr HKCU "${APPKEY}" "Publisher" "MewRelay contributors"
    WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\MewRelay.exe"
    WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegStr HKCU "${APPKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
    WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
    WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
SectionEnd

Section "$(StartupTitle)" SecStartup
    CreateShortcut "$SMSTARTUP\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe" "--background"
SectionEnd

Section /o "$(DesktopTitle)" SecDesktop
    ${IfNot} ${FileExists} "$DESKTOP\MewRelay for Codex.lnk"
        ClearErrors
        CreateShortcut "$DESKTOP\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe" "" "$INSTDIR\MewRelay.exe" 0
        ${IfNot} ${Errors}
            WriteRegDWORD HKCU "${APPKEY}" "OwnsDesktop" 1
        ${EndIf}
    ${EndIf}
SectionEnd

Section -Options
    ${IfNot} ${SectionIsSelected} ${SecStartup}
        !insertmacro RemoveLink "$SMSTARTUP\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe"
    ${EndIf}
    ${IfNot} ${Errors}
        Call FinishMigration
    ${EndIf}
    ${If} $AutoUpgrade == "1"
        IfErrors upgrade_error
        Exec '"$INSTDIR\MewRelay.exe" --updated=$EXEFILE'
        IfErrors upgrade_error
        Goto upgrade_done
        upgrade_error:
            SetErrorLevel 5
            Abort
        upgrade_done:
    ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${SecCore} "$(CoreHelp)"
    !insertmacro MUI_DESCRIPTION_TEXT ${SecStartup} "$(StartupHelp)"
    !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(DesktopHelp)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
    ${GetParameters} $2
    ClearErrors
    ${GetOptions} $2 "/RELAYUPDATE=" $AutoUpgrade
    ${If} ${Errors}
        StrCpy $AutoUpgrade ""
    ${EndIf}
    !insertmacro ValidateTarget
    ReadRegStr $1 HKCU "${APPKEY}" "InstallLocation"
    ${GetParameters} $2
    ClearErrors
    ${GetOptions} $2 "/DESKTOP=" $3
    ${If} $AutoUpgrade == "1"
    ${AndIf} $1 != "$INSTDIR"
        SetErrorLevel 3
        Abort
    ${EndIf}
    ClearErrors
    ${If} $3 == "1"
        !insertmacro SelectSection ${SecDesktop}
    ${EndIf}
    Call DetectChatRelay
    ${If} $Legacy == 1
    ${AndIf} $1 != "$INSTDIR"
        !insertmacro LinkMatches "$DESKTOP\ChatRelay.lnk" "${OLDAPP}\ChatRelay.exe"
        ${If} $Match == 1
            !insertmacro SelectSection ${SecDesktop}
        ${EndIf}
        !insertmacro LinkMatches "$SMSTARTUP\ChatRelay.lnk" "${OLDAPP}\ChatRelay.exe"
        ${If} $Match != 1
            !insertmacro UnselectSection ${SecStartup}
        ${EndIf}
    ${EndIf}
    ClearErrors
    ${If} $1 == "$INSTDIR"
        ${IfNot} ${FileExists} "$SMSTARTUP\MewRelay for Codex.lnk"
            !insertmacro UnselectSection ${SecStartup}
        ${EndIf}
    ${ElseIf} ${FileExists} "$INSTDIR\*.*"
    ${OrIf} ${FileExists} "$SMPROGRAMS\MewRelay for Codex.lnk"
    ${OrIf} ${FileExists} "$SMSTARTUP\MewRelay for Codex.lnk"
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
    !insertmacro RemoveLink "$SMSTARTUP\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe"
    !insertmacro RemoveLink "$SMPROGRAMS\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe"
    Delete "$INSTDIR\MewRelay.exe"
    Delete "$INSTDIR\LICENSE"
    Delete "$INSTDIR\QUICKSTART.txt"
    ReadRegDWORD $2 HKCU "${APPKEY}" "OwnsDesktop"
    ${If} $2 == 1
        !insertmacro RemoveLink "$DESKTOP\MewRelay for Codex.lnk" "$INSTDIR\MewRelay.exe"
    ${EndIf}
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
    DeleteRegKey HKCU "${APPKEY}"
SectionEnd
