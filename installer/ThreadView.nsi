Unicode true
!include MUI2.nsh
!include x64.nsh
!include LogicLib.nsh
!define PRODUCT "ThreadView"
!define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\ThreadView"
Name "ThreadView"
OutFile "..\dist\ThreadView-Setup-${VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\ThreadView"
InstallDirRegKey HKCU "${REGKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 16
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "ThreadView"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileDescription" "ThreadView Setup"
VIAddVersionKey "FileVersion" "${VERSION}.0"
VIAddVersionKey "LegalCopyright" "ThreadView contributors"
!define MUI_ICON "..\src\ThreadView.ico"
!define MUI_UNICON "..\src\ThreadView.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 ThreadView ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "此向导将为当前 Windows 用户安装 ThreadView。$\r$\n$\r$\n请先关闭正在运行的 ThreadView。更新时保留登录和本机设置。$\r$\n$\r$\n运行需要 Microsoft Edge WebView2 Runtime。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\ThreadView.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 ThreadView"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "此版本需要 64 位 Windows。" /SD IDOK
    Abort
  ${EndIf}
FunctionEnd

!macro WaitForExit
  StrCpy $1 0
  check:
    System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\ThreadView.Desktop.Installed")p.r0'
    StrCmp $0 0 ready
    System::Call 'kernel32::CloseHandle(p r0)'
    Sleep 250
    IntOp $1 $1 + 1
    IntCmp $1 32 blocked check blocked
  blocked:
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "请先退出 ThreadView，再点重试。" /SD IDCANCEL IDRETRY check
    Abort
  ready:
!macroend

Section "ThreadView"
  !insertmacro WaitForExit
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /oname=ThreadView.next.exe "..\dist\app\ThreadView.exe"
  IfFileExists "$INSTDIR\ThreadView.exe" 0 swap
  Delete "$INSTDIR\ThreadView.previous.exe"
  ClearErrors
  Rename "$INSTDIR\ThreadView.exe" "$INSTDIR\ThreadView.previous.exe"
  IfErrors fail
  swap:
  ClearErrors
  Rename "$INSTDIR\ThreadView.next.exe" "$INSTDIR\ThreadView.exe"
  IfErrors rollback
  Delete "$INSTDIR\ThreadView.previous.exe"
  SetOutPath "$INSTDIR\Notices"
  File "..\Notices\*.txt"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\ThreadView.lnk" "$INSTDIR\ThreadView.exe"
  CreateShortcut "$DESKTOP\ThreadView.lnk" "$INSTDIR\ThreadView.exe"
  WriteRegStr HKCU "${REGKEY}" "DisplayName" "ThreadView"
  WriteRegStr HKCU "${REGKEY}" "DisplayIcon" "$INSTDIR\ThreadView.exe"
  WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${REGKEY}" "Publisher" "wh23423"
  WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${REGKEY}" "URLInfoAbout" "https://github.com/wh23423/ThreadView"
  WriteRegStr HKCU "${REGKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
  Goto done
  rollback:
  Rename "$INSTDIR\ThreadView.previous.exe" "$INSTDIR\ThreadView.exe"
  fail:
  Delete "$INSTDIR\ThreadView.next.exe"
  MessageBox MB_ICONSTOP "无法替换应用文件。请先关闭程序后重试。" /SD IDOK
  Abort
  done:
SectionEnd

Section "Uninstall"
  !insertmacro WaitForExit
  SetShellVarContext current
  Delete "$DESKTOP\ThreadView.lnk"
  Delete "$SMPROGRAMS\ThreadView.lnk"
  Delete "$INSTDIR\ThreadView.exe"
  Delete "$INSTDIR\Notices\dotnet-LICENSE.txt"
  Delete "$INSTDIR\Notices\dotnet-ThirdPartyNotices.txt"
  Delete "$INSTDIR\Notices\WebView2-LICENSE.txt"
  Delete "$INSTDIR\Notices\WebView2-NOTICE.txt"
  Delete "$INSTDIR\Notices\NSIS-COPYING.txt"
  RMDir "$INSTDIR\Notices"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${REGKEY}"
SectionEnd
