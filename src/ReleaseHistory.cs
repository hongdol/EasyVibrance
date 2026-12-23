using System;
using System.Globalization;
using System.Linq;

namespace EasyVibrance
{
    // Only shipped versions, newest first. Keep summaries available offline.
    internal static class ReleaseHistory
    {
        internal sealed class Change
        {
            internal readonly string Version, Kind;
            internal readonly string[] Text;
            internal Change(string version, string kind, params string[] text)
            {
                Version=version;
                Kind=kind;
                Text=text;
            }
        }

        internal static readonly Change[] Entries = {
            new Change("1.4.0","Added",
                "버전별 변경 내역과 업데이트 설치 시점 선택",
                "Browse release history and choose when to install updates.",
                "バージョン別の変更点と更新タイミングの選択",
                "История версий и выбор времени установки обновлений."),
            new Change("1.4.0","Improved",
                "트레이에서 앱을 여는 메뉴를 하나로 통합",
                "One entry opens the app from the tray menu.",
                "トレイからアプリを開く項目を一つに統合",
                "В меню в трее осталась одна кнопка открытия приложения."),
            new Change("1.3.0","Added",
                "모니터와 프리셋별 HDR 호환 모드 (실험적)",
                "Optional experimental HDR adjustments per monitor and preset.",
                "モニターとプリセットごとの HDR 互換モード（試験版）",
                "Экспериментальный режим HDR для каждого монитора и пресета."),
            new Change("1.3.0","Improved",
                "HDR과 SDR의 원래 감마 값을 구분해 복구",
                "Restore the original gamma in the matching HDR or SDR mode.",
                "HDR と SDR を区別して元のガンマを復元",
                "Восстановление исходной гаммы с учётом режима HDR или SDR."),
            new Change("1.2.0","Added",
                "모니터 설정을 포함한 프리셋을 다른 게임에 복사",
                "Copy presets and monitor settings to another game.",
                "モニター設定を含むプリセットを別のゲームにコピー",
                "Копирование пресета и настроек мониторов в другую игру."),
            new Change("1.2.0","Fixed",
                "상단 아이콘 깨짐과 설치 실패 후 업데이트 확인 오류 수정",
                "Fixed broken title bar icons and update checks after failed installs.",
                "タイトルバーのアイコン表示とインストール失敗後の更新確認を修正",
                "Исправлены значки окна и проверка обновлений после сбоя установки."),
            new Change("1.1.1","Improved",
                "앱과 트레이에 프리즘 V 아이콘 적용",
                "New Prism V icon for the app and system tray.",
                "アプリとトレイに新しいプリズム V アイコンを採用",
                "Новый значок Prism V в приложении и в трее."),
            new Change("1.1.0","Added",
                "실행 중인 게임 검색과 앱 단축키 편집",
                "Find running games and customize app shortcuts.",
                "実行中のゲームの検索とショートカットの編集",
                "Поиск запущенных игр и настройка горячих клавиш."),
            new Change("1.1.0","Improved",
                "트레이로 숨긴 뒤 사용하지 않는 화면 리소스 정리",
                "Release unused window resources when hidden in the tray.",
                "トレイに隠した後に未使用の画面リソースを解放",
                "Освобождение ресурсов окна после сворачивания в трей."),
            new Change("1.0.0","Added",
                "게임별 색상 프리셋, 모니터 지정과 원래 화면 자동 복구",
                "Per-game presets, monitor selection and automatic color restoration.",
                "ゲーム別のプリセット、対象モニターの指定と元の色への自動復元",
                "Пресеты для игр, выбор мониторов и автоматическое восстановление цвета.")
        };

        // The existing latest-release response already contains localized paragraphs.
        // Treat them only as bounded plain text. Never follow URLs from the feed.
        internal static string[] Highlights(string body)
        {
            if (String.IsNullOrEmpty(body) || body.Length>65536) return null;
            string notes=body.Replace("\r\n","\n");
            return Locale.Names.Select(language=>{
                string marker="<summary><strong>"+language+"</strong></summary>\n\n";
                int start=notes.IndexOf(marker,StringComparison.Ordinal);
                if (start<0) return null;
                start+=marker.Length;
                int end=notes.IndexOf('\n',start);
                if (end<0 || end-start>220) return null;
                var line=notes.Substring(start,end-start).Replace("**","").Trim();
                if (line.Length==0 || line.IndexOfAny(new[] {'<','>','[',']'})>=0 ||
                    line.Contains("://") || line.Any(c=>Char.IsControl(c) || Char.IsSurrogate(c) ||
                    Char.GetUnicodeCategory(c)==UnicodeCategory.Format)) return null;
                return line;
            }).ToArray();
        }
    }
}
