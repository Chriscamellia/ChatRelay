Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
ManifestDPIAware true
BrandingText "MewRelay 1.2.1 · Background replies"
Name "MewRelay for Codex · Background"
OutFile "..\dist\MewRelay-Background-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\MewRelay"
VIProductVersion "1.2.1.0"
VIAddVersionKey "ProductName" "MewRelay for Codex"
VIAddVersionKey "ProductVersion" "1.2.1"
VIAddVersionKey "FileDescription" "MewRelay for Codex · Windows x64"
VIAddVersionKey "FileVersion" "1.2.1"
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
!define MUI_COMPONENTSPAGE_TEXT_TOP "$(WelcomeCopy)"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "$(ReadyTitle)"
!define MUI_FINISHPAGE_TEXT "$(ReadyCopy)"
!define MUI_FINISHPAGE_RUN "$INSTDIR\MewRelay.exe"
!define MUI_FINISHPAGE_RUN_PARAMETERS "--linked-codex"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!define MUI_FINISHPAGE_RUN_TEXT "$(LaunchLabel)"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "TradChinese"
!insertmacro MUI_LANGUAGE "Japanese"
!insertmacro MUI_LANGUAGE "Korean"

LangString WelcomeTitle ${LANG_ENGLISH} "Codex (MewRelay) desktop shortcut"
LangString WelcomeTitle ${LANG_SIMPCHINESE} "Codex (MewRelay) 后台回复桌面入口"
LangString WelcomeCopy ${LANG_ENGLISH} "Optional edition. Updates MewRelay in place. Only the new shortcut relays desktop messages locally. Your regular Codex shortcut stays unchanged."
LangString WelcomeCopy ${LANG_SIMPCHINESE} "可选后台版会原位更新喵传。从新入口启动后，桌面通信经喵传在本机转发。原 Codex 快捷方式保持不变。"
LangString ReadyTitle ${LANG_ENGLISH} "Background replies are installed"
LangString ReadyTitle ${LANG_SIMPCHINESE} "后台回复版已安装"
LangString ReadyCopy ${LANG_ENGLISH} "Quit Codex fully when your work is saved. Open Codex (MewRelay). When the control center says Connected, send from a pinned bubble or the kitten while viewing another chat. Use the original shortcut for ordinary mode."
LangString ReadyCopy ${LANG_SIMPCHINESE} "保存工作并完全退出 Codex。打开 Codex (MewRelay)，管理台显示「已连接」后就能最小化，也能在看其他聊天时用气泡或小猫回复。要用普通模式，请退出 Codex 后用原图标启动。"
LangString LaunchLabel ${LANG_ENGLISH} "Start Codex with MewRelay now"
LangString LaunchLabel ${LANG_SIMPCHINESE} "现在用喵传启动 Codex"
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

LangString DesktopTitle ${LANG_ENGLISH} "Control center desktop shortcut"
LangString DesktopTitle ${LANG_SIMPCHINESE} "喵传管理台桌面快捷方式"
LangString DesktopHelp ${LANG_ENGLISH} "Add a separate control center icon to the desktop."
LangString DesktopHelp ${LANG_SIMPCHINESE} "另外在桌面放置一个喵传管理台入口。"

LangString WelcomeTitle ${LANG_TRADCHINESE} "Codex (MewRelay) 背景回覆桌面捷徑"
LangString WelcomeTitle ${LANG_JAPANESE} "Codex (MewRelay) のデスクトップショートカット"
LangString WelcomeTitle ${LANG_KOREAN} "Codex (MewRelay) 바탕 화면 바로 가기"
LangString WelcomeCopy ${LANG_TRADCHINESE} "選用版會更新喵傳。從新捷徑啟動後，桌面訊息由喵傳在本機轉送。原 Codex 捷徑不變。"
LangString WelcomeCopy ${LANG_JAPANESE} "オプション版は MewRelay を更新します。新しいショートカットはローカルで通信を中継します。既存の Codex は変更しません。"
LangString WelcomeCopy ${LANG_KOREAN} "선택 버전은 MewRelay를 업데이트합니다. 새 바로 가기로 실행하면 메시지를 로컬에서 전달합니다. 기존 Codex 바로 가기는 유지됩니다."
LangString ReadyTitle ${LANG_TRADCHINESE} "背景回覆版已安裝"
LangString ReadyTitle ${LANG_JAPANESE} "バックグラウンド返信をインストールしました"
LangString ReadyTitle ${LANG_KOREAN} "백그라운드 답변 버전 설치 완료"
LangString ReadyCopy ${LANG_TRADCHINESE} "儲存工作並完全結束 Codex。從 Codex (MewRelay) 啟動，看到「已連接」即可在最小化時回覆。使用原捷徑可回到一般模式。"
LangString ReadyCopy ${LANG_JAPANESE} "Codex を完全に終了し、Codex (MewRelay) から起動します。接続後は最小化して返信できます。通常の起動には元のショートカットを使います。"
LangString ReadyCopy ${LANG_KOREAN} "Codex를 완전히 종료하고 Codex (MewRelay)를 시작하세요. 연결되면 최소화해서 답변할 수 있습니다. 일반 모드는 기존 바로 가기에서 실행하세요."
LangString LaunchLabel ${LANG_TRADCHINESE} "現在用喵傳啟動 Codex"
LangString LaunchLabel ${LANG_JAPANESE} "今すぐ MewRelay で Codex を起動"
LangString LaunchLabel ${LANG_KOREAN} "지금 MewRelay로 Codex 시작"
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
LangString DesktopTitle ${LANG_TRADCHINESE} "管理台桌面捷徑"
LangString DesktopTitle ${LANG_JAPANESE} "管理画面のデスクトップショートカット"
LangString DesktopTitle ${LANG_KOREAN} "제어 센터 바탕 화면 바로 가기"
LangString DesktopHelp ${LANG_TRADCHINESE} "另外建立管理台桌面捷徑。"
LangString DesktopHelp ${LANG_JAPANESE} "管理画面のアイコンも追加します。"
LangString DesktopHelp ${LANG_KOREAN} "제어 센터 바로 가기도 추가합니다."

LangString LinkedBusy ${LANG_ENGLISH} "Save your work and fully quit Codex started through MewRelay before continuing."
LangString LinkedBusy ${LANG_SIMPCHINESE} "后台连接仍在使用。请保存工作，完全退出由喵传启动的 Codex 后重试。"
LangString LinkedBusy ${LANG_TRADCHINESE} "背景連線使用中。請儲存工作並完全結束由喵傳啟動的 Codex。"
LangString LinkedBusy ${LANG_JAPANESE} "作業を保存し、MewRelay から起動した Codex を完全に終了してから続行してください。"
LangString LinkedBusy ${LANG_KOREAN} "작업을 저장하고 MewRelay로 시작한 Codex를 완전히 종료한 후 계속하세요."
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
Var ClickUpdate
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
    System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\MewRelay.LinkedDesktop.v1") p.r0'
    ${If} $0 != 0
        System::Call 'kernel32::CloseHandle(p r0)'
        MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "$(LinkedBusy)" /SD IDCANCEL IDRETRY retry
        SetErrorLevel 4
        Abort
    ${EndIf}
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
    ${IfNot} ${FileExists} "$SMPROGRAMS\Codex (MewRelay).lnk"
        ClearErrors
        CreateShortcut "$SMPROGRAMS\Codex (MewRelay).lnk" "$INSTDIR\MewRelay.exe" "--linked-codex" "$INSTDIR\MewRelay.exe" 0
        ${IfNot} ${Errors}
            WriteRegDWORD HKCU "${APPKEY}" "OwnsLinkedMenu" 1
        ${EndIf}
    ${EndIf}
    WriteRegStr HKCU "${APPKEY}" "DisplayName" "MewRelay for Codex"
    WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "1.2.1"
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

Section "$(WelcomeTitle)" SecLinked
    StrCpy $Match 0
    ${If} $ClickUpdate == "1"
        !insertmacro LinkMatches "$DESKTOP\Codex (MewRelay).lnk" "$EXEPATH"
        ${If} $Match != 1
            SetErrorLevel 3
            Abort
        ${EndIf}
    ${EndIf}
    ${If} $Match == 1
    ${OrIfNot} ${FileExists} "$DESKTOP\Codex (MewRelay).lnk"
        ClearErrors
        CreateShortcut "$DESKTOP\Codex (MewRelay).lnk" "$INSTDIR\MewRelay.exe" "--linked-codex" "$INSTDIR\MewRelay.exe" 0
        ${IfNot} ${Errors}
            WriteRegDWORD HKCU "${APPKEY}" "OwnsLinkedDesktop" 1
        ${EndIf}
    ${EndIf}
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
    ${If} $ClickUpdate == "1"
        !insertmacro LinkMatches "$DESKTOP\Codex (MewRelay).lnk" "$INSTDIR\MewRelay.exe"
        ${If} $Match != 1
            SetErrorLevel 5
            Abort
        ${EndIf}
        Exec '"$INSTDIR\MewRelay.exe" --linked-codex --updated=$EXEFILE'
        IfErrors upgrade_error
    ${ElseIf} $AutoUpgrade == "1"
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
    !insertmacro MUI_DESCRIPTION_TEXT ${SecLinked} "$(ReadyCopy)"
    !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(DesktopHelp)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function .onInit
    ${GetParameters} $2
    ClearErrors
    ${GetOptions} $2 "/RELAYUPDATE=" $AutoUpgrade
    ${If} ${Errors}
        StrCpy $AutoUpgrade ""
    ${EndIf}
    ; An explicit click on the staged desktop link. The existing session
    ; guard runs before silent mode, so a busy client gets a visible warning.
    ClearErrors
    ${GetOptions} $2 "/LINKEDUPDATE=" $ClickUpdate
    ${If} ${Errors}
        StrCpy $ClickUpdate ""
    ${EndIf}
    ${If} $ClickUpdate == "1"
        System::Call 'kernel32::CreateMutexW(p 0, i 0, w "Local\MewRelay.LinkedClick.v1") p.r3 ?e'
        Pop $4
        ${If} $3 == 0
        ${OrIf} $4 == 183
            SetErrorLevel 4
            Abort
        ${EndIf}
        ${If} $AutoUpgrade != ""
        ${OrIf} $EXEDIR != "$LOCALAPPDATA\MewRelay\Updates"
            SetErrorLevel 3
            Abort
        ${EndIf}
    ${EndIf}
    !insertmacro ValidateTarget
    ReadRegStr $1 HKCU "${APPKEY}" "InstallLocation"
    ${If} $ClickUpdate == "1"
        ; Never adopt another shortcut, install over another version or
        ; accept an arbitrary /D= destination. A lost install key is allowed
        ; only with the fixed directory, prior binary and staged link.
        !insertmacro LinkMatches "$DESKTOP\Codex (MewRelay).lnk" "$EXEPATH"
        ${If} $Match != 1
            SetErrorLevel 3
            Abort
        ${EndIf}
        ${If} $1 != ""
        ${AndIf} $1 != "$INSTDIR"
            SetErrorLevel 3
            Abort
        ${EndIf}
        System::Call 'kernel32::GetFileAttributesW(w "$INSTDIR\MewRelay.exe") i.r3'
        IntOp $3 $3 & 0x400
        ${GetFileVersion} "$INSTDIR\MewRelay.exe" $4
        ${If} $3 != 0
            SetErrorLevel 3
            Abort
        ${EndIf}
        ${If} $4 != "1.2.0.0"
        ${AndIf} $4 != "1.2.1.0"
            SetErrorLevel 3
            Abort
        ${EndIf}
        StrCpy $1 "$INSTDIR"
        SetSilent silent
    ${EndIf}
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
    ReadRegDWORD $2 HKCU "${APPKEY}" "OwnsLinkedMenu"
    ${If} $2 == 1
        !insertmacro RemoveLink "$SMPROGRAMS\Codex (MewRelay).lnk" "$INSTDIR\MewRelay.exe"
    ${EndIf}
    ReadRegDWORD $2 HKCU "${APPKEY}" "OwnsLinkedDesktop"
    ${If} $2 == 1
        !insertmacro RemoveLink "$DESKTOP\Codex (MewRelay).lnk" "$INSTDIR\MewRelay.exe"
    ${EndIf}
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
