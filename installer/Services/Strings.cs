using System.Collections.Generic;
using System.Globalization;

namespace LanguagePackSetup.Services
{
    /// <summary>Installer wording. Korean on Korean Windows, English elsewhere.</summary>
    internal static class Strings
    {
        private static readonly bool Korean = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ko";

        private static readonly Dictionary<string, string[]> All = new Dictionary<string, string[]>
        {
            { "Minimize", new[] { "최소화", "Minimize" } },
            { "Title", new[] { "Antigravity 언어팩", "Antigravity Language Pack" } },
            { "StatusNew", new[] { "Antigravity {0}에 설치할 수 있습니다.", "Ready to install for Antigravity {0}." } },
            { "StatusInstalled", new[] { "Antigravity {0}에 설치되어 있습니다.", "Installed for Antigravity {0}." } },
            { "StatusMissing", new[] { "Antigravity를 찾지 못했습니다.\n설치된 폴더를 선택해 주세요.", "Antigravity was not found. Choose the folder it is installed in." } },
            { "Language", new[] { "표시 언어", "Display language" } },
            { "LanguageHint", new[] { "설치한 뒤에도 설정 > 일반에서 바꿀 수 있습니다.", "You can change it later in Settings > General." } },
            { "SystemLanguage", new[] { "시스템 언어 사용", "Use system language" } },
            { "Install", new[] { "설치", "Install" } },
            { "Update", new[] { "다시 설치", "Reinstall" } },
            { "Choose", new[] { "폴더 선택", "Choose folder" } },
            { "Browse", new[] { "설치 위치 변경", "Change location" } },
            { "Restore", new[] { "원본으로 복구", "Restore original" } },
            { "BrowseTip", new[] { "Antigravity.exe가 있는 폴더를 선택하세요.", "Choose the folder that contains Antigravity.exe." } },
            { "NotAppDir", new[] { "이 폴더에는 Antigravity가 없습니다.\nAntigravity.exe가 있는 폴더를 선택해 주세요.", "Antigravity is not in that folder. Choose the folder that contains Antigravity.exe." } },
            { "CloseTitle", new[] { "Antigravity를 닫아도 될까요?", "Close Antigravity?" } },
            { "CloseDetail", new[] { "적용하려면 Antigravity를 닫아야 합니다.\n실행 중인 에이전트 작업은 중단되며,\n끝나면 Antigravity를 다시 엽니다.", "Antigravity has to close first. Running agents will stop, and Antigravity reopens when this is done." } },
            { "CloseYes", new[] { "닫고 계속", "Close and continue" } },
            { "Cancel", new[] { "취소", "Cancel" } },
            { "RestoreTitle", new[] { "원본으로 복구할까요?", "Restore the original?" } },
            { "RestoreDetail", new[] { "언어팩을 제거하고 원래 상태로 되돌립니다.\n대화와 설정은 그대로 유지됩니다.", "This removes the language pack. Your conversations and settings stay as they are." } },
            { "RestoreYes", new[] { "복구", "Restore" } },
            { "Installing", new[] { "설치하는 중", "Installing" } },
            { "Restoring", new[] { "복구하는 중", "Restoring" } },
            { "StepClose", new[] { "Antigravity를 닫고 있습니다", "Closing Antigravity" } },
            { "StepBackup", new[] { "원본을 백업하고 있습니다", "Backing up the original" } },
            { "StepApply", new[] { "언어팩을 적용하고 있습니다", "Applying the language pack" } },
            { "StepRestore", new[] { "원본으로 되돌리고 있습니다", "Putting the original back" } },
            { "StepFinish", new[] { "마무리하고 있습니다", "Finishing up" } },
            { "InstalledTitle", new[] { "설치했습니다", "Installed" } },
            { "InstalledDetail", new[] { "언어는 설정 > 일반 > 애플리케이션에서\n언제든 바꿀 수 있습니다.", "Change the language any time in Settings > General > Application." } },
            { "RestoredTitle", new[] { "원본으로 복구했습니다", "Original restored" } },
            { "RestoredDetail", new[] { "언어팩을 제거했습니다.", "The language pack has been removed." } },
            { "OpenByHand", new[] { "Antigravity는 직접 열어 주세요.", "Please open Antigravity yourself." } },
            { "Open", new[] { "Antigravity 열기", "Open Antigravity" } },
            { "Done", new[] { "닫기", "Close" } },
            { "FailedTitle", new[] { "끝내지 못했습니다", "That didn't work" } },
            { "FailedAccess", new[] { "Antigravity 파일을 바꿀 권한이 없습니다.\n설치 프로그램을 마우스 오른쪽 버튼으로 눌러\n관리자 권한으로 실행해 주세요.", "No permission to change Antigravity's files. Right-click this installer and run it as administrator." } },
            { "FailedInUse", new[] { "Antigravity는 바뀌지 않았습니다.\n다른 프로그램이 Antigravity 파일을 쓰고 있습니다.\n잠시 뒤 다시 시도해 주세요.", "Antigravity was not changed. Another program is using its files. Try again in a moment." } },
            { "FailedOther", new[] { "Antigravity는 바뀌지 않았습니다.\n{0}", "Antigravity was not changed. {0}" } },
            { "Back", new[] { "돌아가기", "Back" } },
            { "Retry", new[] { "다시 시도", "Try again" } },
            { "StillRunning", new[] { "Antigravity가 닫히지 않습니다.\n직접 닫은 뒤 다시 시도해 주세요.", "Antigravity did not close. Close it yourself and try again." } },
            { "UnknownLayout", new[] { "이 버전의 Antigravity는 구조가 달라\n언어팩을 적용할 수 없습니다.", "This version of Antigravity is laid out differently and is not supported yet." } },
            { "VerifyFailed", new[] { "적용 결과를 확인하지 못했습니다.", "The result could not be verified." } }
        };

        public static string Get(string key, params object[] args)
        {
            string text = All[key][Korean ? 0 : 1];
            return args.Length == 0 ? text : string.Format(text, args);
        }
    }
}
