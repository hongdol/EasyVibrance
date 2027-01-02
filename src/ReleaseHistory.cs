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
            new Change("1.6.0","Added",
                "새 대시보드에서 게임, 프리셋, 대상 모니터를 한눈에 확인하세요. 환경 설정에서 다크 모드를 켜거나 채널 아이콘을 숨길 수 있습니다.",
                "The new dashboard shows the game, preset and target display together. Enable dark mode or hide channel links in Settings.",
                "新しい画面でゲーム、プリセット、対象モニターを一度に確認できます。設定でダークモードやリンクの表示を変更できます。",
                "Игра, профиль и монитор видны вместе. В настройках можно включить тёмную тему или скрыть ссылки."),
            new Change("1.6.0","Added",
                "첫 게임을 추가하면 실제 화면 색상을 바꾸지 않고 예시 이미지로 단축키를 연습할 수 있습니다.",
                "After adding your first game, try shortcuts on a sample without changing display colors.",
                "最初のゲームを追加した後、画面の色を変えずにサンプル画像でショートカットを試せます。",
                "После добавления первой игры сочетания клавиш можно проверить на примере без изменения цветов экрана."),
            new Change("1.6.0","Improved",
                "대상 모니터에서 ACM 호환 모드를 켜면 자동 색 관리를 유지한 채 밝기, 대비, 감마를 조절할 수 있습니다.",
                "Try ACM compatibility for the target display to adjust brightness, contrast and gamma with auto color management on.",
                "対象の画面で ACM 互換モードを有効にすると、自動色管理を維持したまま明るさ、コントラスト、ガンマを調整できます。",
                "Режим совместимости с ACM позволяет менять яркость, контраст и гамму, не отключая автоуправление цветом."),
            new Change("1.6.0","Fixed",
                "색상 상태에서 자동 색 관리로 보류된 항목과 모니터별 마지막 적용 결과를 확인할 수 있습니다.",
                "Color status shows controls paused by auto color management and the last verified result per display.",
                "色の状態に、自動色管理で保留した項目と画面ごとの前回の適用結果を表示します。",
                "В окне состояния цвета видны ограничения автоуправления цветом и результаты последней проверки каждого экрана."),
            new Change("1.6.0","Improved",
                "Windows 포인터 자국이 켜져 있으면 --cursor-pacing 실행 시 NVIDIA 채도 전환 대기를 줄입니다.",
                "With Windows pointer trails on, --cursor-pacing shortens the wait before NVIDIA saturation changes.",
                "Windows のポインターの軌跡が有効な場合、--cursor-pacing で NVIDIA の彩度変更前の待機を短縮します。",
                "При включённом следе указателя Windows параметр --cursor-pacing сокращает ожидание перед изменением насыщенности NVIDIA."),
            new Change("1.5.2","Improved",
                "NVIDIA 채도가 같은 단계로 적용되면 중복 쓰기를 건너뜁니다.",
                "Skip redundant NVIDIA writes for equivalent saturation levels.",
                "NVIDIA で同じ彩度になる場合は重複した書き込みを省きます。",
                "Одинаковый уровень насыщенности NVIDIA не записывается повторно."),
            new Change("1.5.2","Improved",
                "SDR 감마를 적용하고 4초 뒤에 변경 여부를 다시 확인합니다.",
                "Recheck SDR gamma four seconds after applying it.",
                "SDR のガンマを適用してから 4 秒後に再確認します。",
                "Гамма SDR проверяется повторно через четыре секунды."),
            new Change("1.5.2","Fixed",
                "절전 복귀 후에도 기존 프리셋 검토를 마칠 때까지 자동 적용을 보류합니다.",
                "After wake-up, auto-apply waits for review of older presets.",
                "スリープから復帰しても、既存プリセットの確認が終わるまで自動適用を保留します。",
                "После выхода из сна автоприменение ждёт проверки старых пресетов."),
            new Change("1.5.2","Fixed",
                "외부에서 바뀐 색상은 유지합니다.",
                "Keep color changes made by other apps.",
                "他のアプリによる色の変更を維持します。",
                "Внешние изменения цвета сохраняются."),
            new Change("1.5.2","Fixed",
                "등록한 앱이 실행 중이어도 버전을 확인할 수 있습니다.",
                "Check for updates while a registered app is running.",
                "登録アプリの実行中でもバージョンを確認できます。",
                "Проверяйте версию при запущенном приложении."),
            new Change("1.5.2","Improved",
                "다른 게임에 복사하면 HDR 실험 옵션은 꺼집니다.",
                "Copies to other games start with experimental HDR off.",
                "別のゲームにコピーすると実験的な HDR 設定はオフになります。",
                "При копировании в другую игру экспериментальный HDR отключён."),
            new Change("1.5.1","Improved",
                "HDR 안내와 업데이트 배너의 용량을 줄였습니다.",
                "Smaller banners for HDR tips and update notices.",
                "HDR 案内と更新通知の画像を軽量化しました。",
                "Уменьшен размер изображений в подсказках HDR и уведомлениях об обновлении."),
            new Change("1.5.1","Improved",
                "업데이트 배너에 앱과 같은 아이콘을 사용합니다.",
                "The update banner now uses the app icon.",
                "更新通知にアプリと同じアイコンを使うようにしました。",
                "В уведомлении об обновлении теперь используется значок приложения."),
            new Change("1.5.0","Improved",
                "밝기, 대비, 감마에 필요한 설정을 안내합니다.", "See which settings affect brightness, contrast and gamma.", "明るさ、コントラスト、ガンマの調整方法を案内します。", "Узнайте, как настроить яркость, контраст и гамму."),
            new Change("1.5.0","Improved",
                "업데이트 내용을 읽고 필요한 항목만 펼쳐 볼 수 있습니다.", "Expand individual changes before deciding whether to install.", "必要な変更点のみ展開してからインストールを選べます。", "Разверните нужные пункты перед установкой."),
            new Change("1.5.0","Improved",
                "설치를 미루면 대상 모니터 옆에 HDR 안내가 남습니다.", "After postponing, find HDR tips beside the target display.", "更新を延期すると対象モニターの横に HDR の案内が表示されます。", "Если отложить обновление, подсказка HDR появится рядом с выбором монитора."),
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

        // Both legacy summaries and the optional bullet list come from the same
        // bounded response. Only plain text is rendered, never remote links or markup.
        internal sealed class Note
        {
            internal string Title, Summary, Detail;
        }

        static bool Safe(string line,int limit) => !String.IsNullOrWhiteSpace(line) && line.Length<=limit &&
            line.IndexOfAny(new[] { '<','>','[',']' })<0 && !line.Contains("://") &&
            !line.Any(c=>Char.IsControl(c) || Char.IsSurrogate(c) || Char.GetUnicodeCategory(c)==UnicodeCategory.Format);

        static string[] Section(string body,string language)
        {
            string marker="<summary><strong>"+language+"</strong></summary>\n\n";
            int start=body.IndexOf(marker,StringComparison.Ordinal);
            if (start<0) return null;
            start+=marker.Length;
            int end=body.IndexOf("</details>",start,StringComparison.Ordinal);
            if (end<0) end=body.Length;
            return body.Substring(start,Math.Min(8192,end-start)).Split('\n');
        }

        internal static string[] Highlights(string body)
        {
            if (String.IsNullOrEmpty(body) || body.Length>65536) return null;
            string notes=body.Replace("\r\n","\n");
            return Locale.Names.Select(language=>{
                var line=Section(notes,language)?[0].Replace("**","").Trim();
                return Safe(line,220) ? line : null;
            }).ToArray();
        }

        internal static Note[][] Details(string body)
        {
            if (String.IsNullOrEmpty(body) || body.Length>65536) return null;
            var notes=body.Replace("\r\n","\n");
            return Locale.Names.Select(language=>{
                var lines=Section(notes,language);
                if (lines==null) return null;
                var rows=new System.Collections.Generic.List<Note>();
                for (int i=1;i<lines.Length && rows.Count<8;i++)
                {
                    string line=lines[i];
                    if (!line.StartsWith("- **",StringComparison.Ordinal)) continue;
                    int end=line.IndexOf("** ",4,StringComparison.Ordinal);
                    if (end<5) continue;
                    string title=line.Substring(4,end-4).Trim(), summary=line.Substring(end+3).Trim();
                    if (!Safe(title,70) || !Safe(summary,220)) continue;
                    string detail=i+1<lines.Length && lines[i+1].StartsWith("  ",StringComparison.Ordinal)
                        ? lines[++i].Trim() : null;
                    rows.Add(new Note { Title=title, Summary=summary, Detail=Safe(detail,360) ? detail : null });
                }
                return rows.ToArray();
            }).ToArray();
        }
    }
}
