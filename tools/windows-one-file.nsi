; The whole game in one .exe for a classroom: a double click unpacks it once and starts it.
; No administrator, no questions. Made by tools/build-player.sh windows, which passes GAME, OUT, BUILD and the game's ICON.
Unicode true
SetCompressor lzma
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "x64.nsh"

Name "FlyZone TwinResQ"
OutFile "${OUT}"
!ifdef ICON
  Icon "${ICON}"
!endif
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\FlyZone TwinResQ"
BrandingText " "
AutoCloseWindow true
ShowInstDetails nevershow
Page instfiles

LoadLanguageFile "${NSISDIR}\Contrib\Language files\Turkish.nlf"
LoadLanguageFile "${NSISDIR}\Contrib\Language files\English.nlf"
LoadLanguageFile "${NSISDIR}\Contrib\Language files\Arabic.nlf"
LangString Wait ${LANG_TURKISH} "Oyun hazırlanıyor. Birazdan kendiliğinden açılacak."
LangString Wait ${LANG_ENGLISH} "Getting the game ready. It opens by itself in a moment."
LangString Wait ${LANG_ARABIC} "يجري تجهيز اللعبة. ستفتح من تلقاء نفسها بعد قليل."
LangString Old ${LANG_TURKISH} "Oyun 64 bit Windows 10 ya da 11 ister."
LangString Old ${LANG_ENGLISH} "The game needs 64-bit Windows 10 or 11."
LangString Old ${LANG_ARABIC} "تحتاج اللعبة إلى Windows 10 أو 11 بنظام 64 بت."
LangString Space ${LANG_TURKISH} "Diskte yeterli yer yok. Oyun için 600 MB boş yer açın."
LangString Space ${LANG_ENGLISH} "The disk is full. The game needs 600 MB of free space."
LangString Space ${LANG_ARABIC} "لا توجد مساحة كافية على القرص. تحتاج اللعبة إلى 600 ميغابايت."
Caption "FlyZone TwinResQ"
SubCaption 3 " "
SubCaption 4 " "

Var Options

Function Play
  SetOutPath "$INSTDIR"
  Exec '"$INSTDIR\FlyZone-TwinResQ.exe" $Options'
FunctionEnd

Function .onInit
  ${GetParameters} $Options
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "$(Old)"
    Quit
  ${EndIf}
  ; A second double click while the first one still unpacks does nothing.
  System::Call 'kernel32::CreateMutex(p 0, i 0, t "FlyZoneTwinResQ-unpack") p .r1 ?e'
  Pop $0
  ${If} $0 = 183
    Quit
  ${EndIf}
  ; Unpacked before: straight into the game. The mark is written last, so half a copy does not count.
  ClearErrors
  FileOpen $1 "$INSTDIR\build.txt" r
  ${IfNot} ${Errors}
    FileRead $1 $2
    FileClose $1
    ${If} $2 == "${BUILD}"
    ${AndIf} ${FileExists} "$INSTDIR\FlyZone-TwinResQ.exe"
      Call Play
      Quit
    ${EndIf}
  ${EndIf}
  ${GetRoot} "$INSTDIR" $3
  ${DriveSpace} "$3\" "/D=F /S=M" $4
  ${If} $4 < 600
    MessageBox MB_ICONSTOP "$(Space)"
    Quit
  ${EndIf}
FunctionEnd

Section
  DetailPrint "$(Wait)"
  SetDetailsPrint none
  ; Only the game's own folders of an older version go; settings are kept by Windows elsewhere.
  Delete "$INSTDIR\build.txt"
  RMDir /r "$INSTDIR\FlyZone-TwinResQ_Data"
  RMDir /r "$INSTDIR\MonoBleedingEdge"
  RMDir /r "$INSTDIR\D3D12"
  SetOutPath "$INSTDIR"
  File /r /x "*DoNotShip*" /x "*DontShipItWithYourGame*" "${GAME}/*"
  ${If} ${Errors}
    Abort
  ${EndIf}
  FileOpen $1 "$INSTDIR\build.txt" w
  FileWrite $1 "${BUILD}"
  FileClose $1
  Call Play
SectionEnd
