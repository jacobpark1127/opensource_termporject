using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SimulationView
{
    // 이름 입력 모달 (모델 저장 · 리더보드 등록 공용)
    RectTransform nameInputModal;
    Text nameModalTitle, nameModalSubtitle, nameModalError, nameModalSaveText;
    InputField nameModalInput;
    Func<string, bool> nameModalSubmit;

    // 다중 모델 선택 · 삭제 목록 모달
    RectTransform modelListModal, modelListContent;
    Text modelListTitle, modelListStatus;
    Action modelListRefresh;

    // 우측 상단 트로피 버튼 & 비차단(Non-blocking) 플로팅 리더보드 창
    Button trophyButton;
    Image trophyBtnBg, trophyIconImg;
    RectTransform leaderboardWindow, leaderboardListContent;
    Text leaderboardStatusText;
    bool leaderboardOpen;

    // 우측 상단 전체화면 ↔ 창 모드 전환 버튼 (전 화면 상시 표시)
    Button fullscreenButton;
    Image fullscreenBtnBg, fullscreenIconImg;
    TooltipTrigger fullscreenTooltipTrigger;

    // 설정창 현재 선택 모델 라벨 및 선택 버튼
    Text motorSelectedModelLabel, courseWalkModelLabel, courseJumpModelLabel, courseNavModelLabel;
    Button motorPickModelBtn, courseWalkPickBtn, courseJumpPickBtn;
    RectTransform courseLearnedAiGroup;
    Button courseResLeaderboardBtn;

    void BuildLibraryAndLeaderboard(RectTransform root, SimulationApp app, MotorSimulation motor)
    {
        BuildNameInputModal(root);
        BuildModelListModal(root);
        BuildLeaderboardUi(root);
    }

    // ==================== 1. 이름 입력 모달 ====================

    void BuildNameInputModal(RectTransform root)
    {
        nameInputModal = Box(root, "Name input overlay", new Color(.03f, .035f, .045f, .78f));
        Fill(nameInputModal);
        var card = CenteredCard(nameInputModal, "Name input card", 460, 10, 26, out _);

        nameModalTitle = Label(card, "모델 저장", 21, 28, ink, TextAnchor.MiddleCenter, bold: true);
        nameModalSubtitle = Label(card, "저장할 이름을 입력하세요.", 13, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.25f);
        UiKit.AddDivider(card);

        nameModalInput = Input(card, "", "예: 테크뇽_걷기_01", 38);
        nameModalError = Label(card, "", 12, 0, new Color(.96f, .64f, .62f), TextAnchor.MiddleCenter);

        var row = Row(card, 10);
        nameModalSaveText = MakeButton(row, "저장", () =>
        {
            if (nameModalSubmit == null) return;
            if (nameModalSubmit(nameModalInput.text))
            {
                nameModalSubmit = null;
                nameInputModal.gameObject.SetActive(false);
            }
        }, true, 40).GetComponentInChildren<Text>();
        MakeButton(row, "취소", () =>
        {
            nameModalSubmit = null;
            nameInputModal.gameObject.SetActive(false);
        }, false, 40);

        nameInputModal.gameObject.SetActive(false);
    }

    public void OpenNameInputModal(string title, string subtitle, string defaultName, string saveCaption,
        Func<string, bool> onSubmit)
    {
        tooltip?.Hide();
        nameModalTitle.text = title;
        nameModalSubtitle.text = subtitle;
        nameModalInput.text = defaultName ?? "";
        nameModalError.text = "";
        nameModalSaveText.text = string.IsNullOrEmpty(saveCaption) ? "저장" : saveCaption;
        nameModalSubmit = onSubmit;
        SyncLayerOrder();
        OpenCard(nameInputModal);
    }

    void SetNameModalError(string message)
    {
        nameModalError.text = message ?? "";
        if (nameModalTitle != null && nameModalTitle.transform.parent is RectTransform card)
            RebuildLayout(card);
        UpdateLayout();
    }

    public void PromptSaveMotorModel(Action<string> onSaved = null)
    {
        string suggestion = motor.SuggestLastTrainedModelName();
        OpenNameInputModal(
            "물리 학습 모델 저장",
            "원하는 이름으로 여러 모델을 보관하고 목록에서 선택할 수 있습니다.",
            suggestion,
            "저장",
            raw =>
            {
                string clean = ModelLibrary.SanitizeName(raw);
                if (string.IsNullOrEmpty(clean))
                {
                    SetNameModalError("유효한 모델 이름을 입력하세요. (특수문자 제외)");
                    return false;
                }
                if (motor.LastTrainedModelNameExists(clean))
                {
                    nameInputModal.gameObject.SetActive(false);
                    ConfirmThree(
                        $"'{clean}' 이름의 모델이 이미 있습니다.\n덮어쓰시겠습니까?",
                        "덮어쓰기",
                        "새 이름으로 저장 (자동 번호)",
                        "취소",
                        onPrimary: () =>
                        {
                            if (motor.SaveLastTrainedModelNamed(clean, overwrite: true, out string msg, out _))
                                onSaved?.Invoke(msg);
                        },
                        onSecondary: () =>
                        {
                            if (motor.SaveLastTrainedModelNamed(clean, overwrite: false, out string msg, out _))
                                onSaved?.Invoke(msg);
                        });
                    return true;
                }
                if (motor.SaveLastTrainedModelNamed(clean, overwrite: false, out string okMsg, out _))
                {
                    onSaved?.Invoke(okMsg);
                    return true;
                }
                SetNameModalError(okMsg);
                return false;
            });
    }

    public void PromptSaveNavigationModel(Action<string> onSaved = null)
    {
        string suggestion = app.SuggestNavigationModelName();
        OpenNameInputModal(
            "길찾기 AI 모델 저장",
            "원하는 이름으로 여러 길찾기 정책을 저장하고 불러올 수 있습니다.",
            suggestion,
            "저장",
            raw =>
            {
                string clean = ModelLibrary.SanitizeName(raw);
                if (string.IsNullOrEmpty(clean))
                {
                    SetNameModalError("유효한 모델 이름을 입력하세요. (특수문자 제외)");
                    return false;
                }
                if (app.NavigationModelNameExists(clean))
                {
                    nameInputModal.gameObject.SetActive(false);
                    ConfirmThree(
                        $"'{clean}' 이름의 길찾기 모델이 이미 있습니다.\n덮어쓰시겠습니까?",
                        "덮어쓰기",
                        "새 이름으로 저장 (자동 번호)",
                        "취소",
                        onPrimary: () =>
                        {
                            if (app.SaveNavigationNamed(clean, overwrite: true, out string msg))
                                onSaved?.Invoke(msg);
                        },
                        onSecondary: () =>
                        {
                            if (app.SaveNavigationNamed(clean, overwrite: false, out string msg))
                                onSaved?.Invoke(msg);
                        });
                    return true;
                }
                if (app.SaveNavigationNamed(clean, overwrite: false, out string okMsg))
                {
                    onSaved?.Invoke(okMsg);
                    return true;
                }
                SetNameModalError(okMsg);
                return false;
            });
    }

    public void PromptSaveLeaderboard(Action<string> onSaved = null)
    {
        string suggestion = motor.SuggestCourseLeaderboardName();
        OpenNameInputModal(
            "리더보드에 기록 저장",
            "최종 장애물 달리기 상위 5위 기록과 사용된 모델 조합을 함께 저장합니다.",
            suggestion,
            "리더보드 등록",
            raw =>
            {
                string clean = ModelLibrary.SanitizeName(raw);
                if (string.IsNullOrEmpty(clean))
                {
                    SetNameModalError("유효한 기록 이름을 입력하세요.");
                    return false;
                }
                if (motor.SaveLastCourseToLeaderboard(clean, out string msg))
                {
                    onSaved?.Invoke(msg);
                    return true;
                }
                SetNameModalError(msg);
                return false;
            });
    }

    // ==================== 2. 다중 모델 목록 선택 · 삭제 모달 ====================

    void BuildModelListModal(RectTransform root)
    {
        modelListModal = Box(root, "Model list overlay", new Color(.03f, .035f, .045f, .78f));
        Fill(modelListModal);
        var card = CenteredCard(modelListModal, "Model list card", 520, 10, 24, out _);

        modelListTitle = Label(card, "저장된 모델 목록", 21, 28, ink, TextAnchor.MiddleCenter, bold: true);
        Label(card, "원하는 모델 이름을 클릭하면 즉시 불러옵니다.", 12, 18, muted, TextAnchor.MiddleCenter);
        UiKit.AddDivider(card);

        var listBox = RoundedBox(card, "ModelListBox", UiKit.CardInset);
        UiKit.AddBorder(listBox, UiKit.CardBorder);
        var boxLe = listBox.gameObject.AddComponent<LayoutElement>();
        boxLe.minHeight = boxLe.preferredHeight = 290f;
        boxLe.flexibleHeight = 0f;

        modelListContent = ScrollContent(listBox, 4f);
        Vertical(modelListContent, 6);
        modelListContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 12, 8, 8);

        modelListStatus = Label(card, "", 12, 0, muted, TextAnchor.MiddleCenter);
        MakeButton(card, "닫기", () => modelListModal.gameObject.SetActive(false), false, 38);

        modelListModal.gameObject.SetActive(false);
    }

    public void OpenMotorModelPicker(MotorTask kind, bool forCourse = false)
    {
        tooltip?.Hide();
        string taskName = kind == MotorTask.Walk ? "걷기" : "점프";
        string charName = app.CurrentCharacter == CharacterKind.Human ? "사람" : "테크뇽";
        modelListTitle.text = $"{charName} · 저장된 {taskName} 모델";
        modelListStatus.text = "";

        modelListRefresh = () =>
        {
            var entries = ModelLibrary.ListMotorModels(kind, app.CurrentCharacter);
            PopulateModelList(entries,
                onSelect: entry =>
                {
                    if (motor.SelectSavedMotorModel(kind, entry, out string msg))
                    {
                        if (forCourse)
                        {
                            if (kind == MotorTask.Walk) SetCourseWalkSource(MotorSource.Learned);
                            else SetCourseJumpSource(MotorSource.Learned);
                        }
                        else SetMotorDemoSource(MotorSource.Learned);
                        modelListModal.gameObject.SetActive(false);
                    }
                    else
                    {
                        modelListStatus.text = msg;
                        modelListStatus.color = new Color(.96f, .64f, .62f);
                    }
                },
                onDelete: entry =>
                {
                    ModelLibrary.DeleteModelEntry(entry);
                    motor.OnSavedModelDeleted(kind, app.CurrentCharacter, entry.name);
                    modelListStatus.text = $"'{entry.name}' 모델을 삭제했습니다.";
                    modelListStatus.color = muted;
                    RefreshSelectedModelLabels();
                    modelListRefresh?.Invoke();
                });
        };

        modelListRefresh();
        SyncLayerOrder();
        OpenCard(modelListModal);
    }

    public void OpenNavigationModelPicker(bool forCourse)
    {
        tooltip?.Hide();
        modelListTitle.text = forCourse ? "최종 코스용 길찾기 AI 모델 선택" : "저장된 길찾기 AI 모델 목록";
        modelListStatus.text = "";

        modelListRefresh = () =>
        {
            var entries = ModelLibrary.ListNavigationModels();
            PopulateModelList(entries,
                onSelect: entry =>
                {
                    bool ok = forCourse
                        ? app.SelectSavedNavigationForCourse(entry, out string msg)
                        : app.OpenSavedNavigationEntry(entry, out msg);
                    if (ok)
                    {
                        if (forCourse) SetCourseNavMode(CourseNavMode.LearnedAi);
                        modelListModal.gameObject.SetActive(false);
                    }
                    else
                    {
                        modelListStatus.text = msg;
                        modelListStatus.color = new Color(.96f, .64f, .62f);
                    }
                },
                onDelete: entry =>
                {
                    ModelLibrary.DeleteModelEntry(entry);
                    app.OnSavedNavigationModelDeleted(entry.name);
                    modelListStatus.text = $"'{entry.name}' 모델을 삭제했습니다.";
                    modelListStatus.color = muted;
                    RefreshSelectedModelLabels();
                    modelListRefresh?.Invoke();
                });
        };

        modelListRefresh();
        SyncLayerOrder();
        OpenCard(modelListModal);
    }

    void PopulateModelList(List<SavedModelEntry> entries, Action<SavedModelEntry> onSelect, Action<SavedModelEntry> onDelete)
    {
        for (int i = modelListContent.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(modelListContent.GetChild(i).gameObject);

        if (entries == null || entries.Count == 0)
        {
            Label(modelListContent, "저장된 모델이 아직 없습니다.\n학습 완료 후 결과창에서 이름을 입력해 저장해 보세요.",
                13, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.35f);
        }
        else
        {
            foreach (var entry in entries)
            {
                var captured = entry;
                var row = Rect(modelListContent, "ModelRow_" + captured.name);
                var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6;
                hlg.childControlWidth = hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                var rowLe = row.gameObject.AddComponent<LayoutElement>();
                rowLe.minHeight = 52f;
                rowLe.flexibleHeight = 0f;

                var selectRect = RoundedBox(row, "SelectModel_" + captured.name, Color.white);
                UiKit.AddBorder(selectRect, UiKit.CardBorder);
                selectRect.gameObject.AddComponent<RectMask2D>();
                var selLe = selectRect.gameObject.AddComponent<LayoutElement>();
                selLe.minHeight = 52f;
                selLe.flexibleWidth = 1f;
                var selBtn = selectRect.gameObject.AddComponent<Button>();
                selBtn.targetGraphic = selectRect.GetComponent<Image>();
                UiKit.StyleButton(selBtn, false);
                selBtn.onClick.AddListener(() => onSelect(captured));

                var tv = selectRect.gameObject.AddComponent<VerticalLayoutGroup>();
                tv.padding = new RectOffset(10, 10, 7, 7);
                tv.spacing = 3;
                tv.childControlWidth = tv.childControlHeight = true;
                tv.childForceExpandWidth = true;
                tv.childForceExpandHeight = false;
                tv.childAlignment = TextAnchor.MiddleLeft;
                Label(selectRect, captured.name, 13, 0, ink, TextAnchor.UpperLeft, bold: true, lineSpacing: 1.2f);
                string sub = string.IsNullOrEmpty(captured.savedAt)
                    ? captured.summary
                    : $"{captured.summary}  ·  {captured.savedAt}";
                Label(selectRect, sub, 11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.2f);

                var delBtn = MakeButton(row, "삭제", () => onDelete(captured), false, 38, fontSizeOverride: 12);
                UiKit.StyleButton(delBtn, false, customBase: new Color(.36f, .16f, .18f, 1f));
                var delLe = delBtn.GetComponent<LayoutElement>();
                delLe.minWidth = delLe.preferredWidth = 56f;
                delLe.flexibleWidth = 0f;
            }
        }

        RebuildLayout(modelListContent);
        var sr = modelListContent.GetComponentInParent<ScrollRect>();
        if (sr != null)
        {
            sr.StopMovement();
            sr.content.anchoredPosition = Vector2.zero;
        }
    }

    public void RefreshSelectedModelLabels()
    {
        if (motor == null || app == null) return;

        // 걷기 · 점프 학습 화면 시연 버전 동기화
        bool motorLearned = MotorDemoSource == MotorSource.Learned;
        if (motorSelectedModelLabel != null)
        {
            var kind = previousMotorTask ?? motor.CurrentTask;
            string kindTxt = kind == MotorTask.Walk ? "걷기" : "점프";
            motorSelectedModelLabel.text = motorLearned
                ? $"선택된 {kindTxt} 모델: {motor.SelectedMotorModelLabel(kind)}"
                : $"선택된 {kindTxt} 모델: 기본 추천 버전";
        }
        if (motorPickModelBtn != null)
            motorPickModelBtn.gameObject.SetActive(motorLearned);

        // 최종 장애물 달리기: 걷기 방식 동기화
        bool walkLearned = CourseWalkSource == MotorSource.Learned;
        if (courseWalkModelLabel != null)
            courseWalkModelLabel.text = walkLearned
                ? $"선택된 걷기 모델: {motor.SelectedMotorModelLabel(MotorTask.Walk)}"
                : "선택된 걷기 모델: 기본 추천 버전";
        if (courseWalkPickBtn != null)
            courseWalkPickBtn.gameObject.SetActive(walkLearned);

        // 최종 장애물 달리기: 점프 방식 동기화
        bool jumpLearned = CourseJumpSource == MotorSource.Learned;
        if (courseJumpModelLabel != null)
            courseJumpModelLabel.text = jumpLearned
                ? $"선택된 점프 모델: {motor.SelectedMotorModelLabel(MotorTask.Jump)}"
                : "선택된 점프 모델: 기본 추천 버전";
        if (courseJumpPickBtn != null)
            courseJumpPickBtn.gameObject.SetActive(jumpLearned);

        // 최종 장애물 달리기: 길찾기 방식 동기화 (사용자 AI 선택 시에만 노출)
        bool navLearned = CourseNavigationMode == CourseNavMode.LearnedAi;
        if (courseLearnedAiGroup != null)
            courseLearnedAiGroup.gameObject.SetActive(navLearned);
        if (courseNavModelLabel != null && navLearned)
            courseNavModelLabel.text = $"선택된 길찾기 모델: {app.SelectedNavigationModelLabel}";

        if (motorScrollContent != null && motorPanel != null && motorPanel.gameObject.activeInHierarchy)
            RebuildLayout(motorScrollContent);
    }

    // ==================== 3. 우측 상단 트로피 버튼 & 비차단 플로팅 리더보드 ====================

    void BuildLeaderboardUi(RectTransform root)
    {
        // 우측 상단 고정 트로피 아이콘 버튼 (40x38, cameraToolbar와 같은 상단 라인)
        var btnRect = RoundedBox(root, "TrophyButton", Color.white);
        UiKit.AddBorder(btnRect, UiKit.CardBorder);
        btnRect.anchorMin = btnRect.anchorMax = btnRect.pivot = new Vector2(1f, 1f);
        btnRect.anchoredPosition = new Vector2(-14f, -12f);
        btnRect.sizeDelta = new Vector2(40f, 38f);
        trophyBtnBg = btnRect.GetComponent<Image>();

        trophyButton = btnRect.gameObject.AddComponent<Button>();
        trophyButton.targetGraphic = trophyBtnBg;
        UiKit.StyleButton(trophyButton, false, customBase: UiKit.HudGlass);
        trophyButton.onClick.AddListener(ToggleLeaderboardWindow);

        var iconGo = new GameObject("TrophyIcon", typeof(RectTransform), typeof(Image));
        var iconRt = (RectTransform)iconGo.transform;
        iconRt.SetParent(btnRect, false);
        iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(.5f, .5f);
        iconRt.sizeDelta = new Vector2(22f, 22f);
        iconRt.anchoredPosition = Vector2.zero;
        trophyIconImg = iconGo.GetComponent<Image>();
        trophyIconImg.sprite = UiKit.TrophySprite;
        trophyIconImg.preserveAspect = true;
        trophyIconImg.color = new Color(.96f, .79f, .35f, 1f);
        trophyIconImg.raycastTarget = false;

        var tipTrigger = btnRect.gameObject.AddComponent<TooltipTrigger>();
        tipTrigger.Bind(tooltip, "최종 트랙 리더보드",
            "최종 장애물 달리기 상위 5개 완주 기록을 확인하고 모델을 바로 불러옵니다.",
            badgeImage: null,
            shouldShow: () => !IsLeaderboardOpen,
            preferBelow: true);

        // 우측 상단 고정 전체화면 ↔ 창 모드 전환 버튼 (40x38, 트로피 버튼 왼쪽 옆 · 전 화면 상시 표시)
        var fsRect = RoundedBox(root, "FullscreenButton", Color.white);
        UiKit.AddBorder(fsRect, UiKit.CardBorder);
        fsRect.anchorMin = fsRect.anchorMax = fsRect.pivot = new Vector2(1f, 1f);
        fsRect.anchoredPosition = new Vector2(-14f, -12f);
        fsRect.sizeDelta = new Vector2(40f, 38f);
        fullscreenBtnBg = fsRect.GetComponent<Image>();

        fullscreenButton = fsRect.gameObject.AddComponent<Button>();
        fullscreenButton.targetGraphic = fullscreenBtnBg;
        UiKit.StyleButton(fullscreenButton, false, customBase: UiKit.HudGlass);
        fullscreenButton.onClick.AddListener(() =>
        {
            tooltip?.Hide();
            app.ToggleFullscreen();
        });

        var fsIconGo = new GameObject("FullscreenIcon", typeof(RectTransform), typeof(Image));
        var fsIconRt = (RectTransform)fsIconGo.transform;
        fsIconRt.SetParent(fsRect, false);
        fsIconRt.anchorMin = fsIconRt.anchorMax = fsIconRt.pivot = new Vector2(.5f, .5f);
        fsIconRt.sizeDelta = new Vector2(20f, 20f);
        fsIconRt.anchoredPosition = Vector2.zero;
        fullscreenIconImg = fsIconGo.GetComponent<Image>();
        fullscreenIconImg.preserveAspect = true;
        fullscreenIconImg.color = ink;
        fullscreenIconImg.raycastTarget = false;

        fullscreenTooltipTrigger = fsRect.gameObject.AddComponent<TooltipTrigger>();
        fullscreenTooltipTrigger.Bind(tooltip, "전체화면 전환 (F11 / Alt+Enter)",
            "모니터 해상도에 맞춰 전체화면으로 전환합니다.",
            badgeImage: null,
            shouldShow: null,
            preferBelow: true);
        RefreshFullscreenButtonVisual();

        // 트로피 바로 아래 비차단(Non-blocking) 플로팅 리더보드 창 (배경 딤 없음 · ModalOpen 제외)
        leaderboardWindow = RoundedBox(root, "FloatingLeaderboardWindow", UiKit.PanelBg);
        UiKit.AddBorder(leaderboardWindow, new Color(.36f, .40f, .47f, .92f));
        leaderboardWindow.anchorMin = leaderboardWindow.anchorMax = leaderboardWindow.pivot = new Vector2(1f, 1f);
        leaderboardWindow.anchoredPosition = new Vector2(-14f, -60f);
        leaderboardWindow.sizeDelta = new Vector2(384f, 452f);
        Vertical(leaderboardWindow, 8, 12);

        // 헤더 행: 트로피 아이콘 + 타이틀 + 접기 버튼
        var head = Rect(leaderboardWindow, "LeaderboardHeader");
        var headHlg = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        headHlg.spacing = 8;
        headHlg.childControlWidth = headHlg.childControlHeight = true;
        headHlg.childForceExpandWidth = headHlg.childForceExpandHeight = false;
        headHlg.childAlignment = TextAnchor.MiddleLeft;
        var headLe = head.gameObject.AddComponent<LayoutElement>();
        headLe.minHeight = headLe.preferredHeight = 28f;
        headLe.flexibleHeight = 0f;

        var miniIconGo = new GameObject("MiniTrophy", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        miniIconGo.transform.SetParent(head, false);
        var miniLe = miniIconGo.GetComponent<LayoutElement>();
        miniLe.minWidth = miniLe.preferredWidth = 18f;
        miniLe.minHeight = miniLe.preferredHeight = 18f;
        miniLe.flexibleWidth = miniLe.flexibleHeight = 0f;
        var miniImg = miniIconGo.GetComponent<Image>();
        miniImg.sprite = UiKit.TrophySprite;
        miniImg.preserveAspect = true;
        miniImg.color = new Color(.96f, .79f, .35f, 1f);
        miniImg.raycastTarget = false;

        UiKit.CreateCrispText(head, font, "최종 트랙 리더보드 (TOP 5)", 14, 24f, ink, TextAnchor.MiddleLeft,
            bold: true, fillParent: false, flexibleWidth: 1f);

        var closeBtn = MakeButton(head, "접기", () => SetLeaderboardOpen(false), false, 26, fontSizeOverride: 12);
        var closeLe = closeBtn.GetComponent<LayoutElement>();
        closeLe.minWidth = closeLe.preferredWidth = 48f;
        closeLe.flexibleWidth = 0f;

        UiKit.AddDivider(leaderboardWindow);

        var scrollWrap = RoundedBox(leaderboardWindow, "LeaderboardScrollWrap", UiKit.CardInset);
        UiKit.AddBorder(scrollWrap, UiKit.CardBorder);
        var swLe = scrollWrap.gameObject.AddComponent<LayoutElement>();
        swLe.minHeight = 160f;
        swLe.flexibleHeight = 1f;

        leaderboardListContent = ScrollContent(scrollWrap, 2f);
        Vertical(leaderboardListContent, 7);
        leaderboardListContent.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 12, 8, 8);

        leaderboardStatusText = Label(leaderboardWindow, "시뮬레이션 진행 중에도 자유롭게 열고 닫을 수 있습니다.", 11, 0, muted, TextAnchor.MiddleLeft);

        trophyButton.gameObject.SetActive(false);
        leaderboardWindow.gameObject.SetActive(false);
    }

    public bool IsLeaderboardOpen => leaderboardOpen && leaderboardWindow != null && leaderboardWindow.gameObject.activeSelf;

    public void ToggleLeaderboardWindow() => SetLeaderboardOpen(!leaderboardOpen);

    public void SetLeaderboardOpen(bool open)
    {
        leaderboardOpen = open;
        if (leaderboardWindow == null) return;
        if (open)
            tooltip?.Hide();
        leaderboardWindow.gameObject.SetActive(open);
        if (open)
            RefreshLeaderboardWindow();
        if (trophyButton != null)
            UiKit.StyleButton(trophyButton, false, customBase: open ? new Color(.22f, .27f, .36f, 1f) : UiKit.HudGlass);
        UpdateLeaderboardWindowSize();
        PositionCameraControls();
        SyncLayerOrder();
        if (open)
        {
            RebuildLayout(leaderboardWindow);
            RebuildLayout(leaderboardListContent);
        }
    }

    float LeaderboardWindowWidth => layoutSize.x > 0f ? Mathf.Min(384f, layoutSize.x - 28f) : 384f;

    void UpdateLeaderboardWindowSize()
    {
        if (leaderboardWindow == null || layoutSize.y <= 0f) return;
        float maxH = Mathf.Clamp(layoutSize.y - 76f, 200f, 476f);
        leaderboardWindow.sizeDelta = new Vector2(LeaderboardWindowWidth, maxH);
    }

    void PositionTopRightButtons()
    {
        if (fullscreenButton == null) return;
        bool trophyVisible = trophyButton != null && trophyButton.gameObject.activeSelf;
        var fsRt = (RectTransform)fullscreenButton.transform;
        fsRt.anchoredPosition = new Vector2(trophyVisible ? -62f : -14f, -12f);
    }

    public void RefreshFullscreenButtonVisual()
    {
        if (fullscreenButton == null || fullscreenIconImg == null) return;
        bool isFull = app != null && app.IsFullscreen;
        fullscreenIconImg.sprite = isFull ? UiKit.FullscreenExitSprite : UiKit.FullscreenEnterSprite;
        fullscreenIconImg.color = isFull ? new Color(.75f, .88f, 1f, 1f) : ink;
        if (fullscreenTooltipTrigger != null)
        {
            if (isFull)
                fullscreenTooltipTrigger.SetContent("창 모드로 복원 (F11 / Alt+Enter)",
                    "직전 창 크기로 돌아가며 테두리 드래그와 최대화 버튼으로 자유롭게 조절할 수 있습니다.");
            else
                fullscreenTooltipTrigger.SetContent("전체화면 전환 (F11 / Alt+Enter)",
                    "모니터 네이티브 해상도에 맞춰 전체화면으로 전환합니다.");
        }
    }

    bool IsOverLeaderboardUi(Vector2 screen)
    {
        if (fullscreenButton != null && fullscreenButton.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)fullscreenButton.transform, screen))
            return true;
        if (trophyButton != null && trophyButton.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)trophyButton.transform, screen))
            return true;
        if (leaderboardWindow != null && leaderboardWindow.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint(leaderboardWindow, screen))
            return true;
        return false;
    }

    public void RefreshLeaderboardWindow()
    {
        if (leaderboardListContent == null) return;
        for (int i = leaderboardListContent.childCount - 1; i >= 0; i--)
            UnityEngine.Object.Destroy(leaderboardListContent.GetChild(i).gameObject);

        var entries = ModelLibrary.ListLeaderboard();
        if (entries.Count == 0)
        {
            Label(leaderboardListContent,
                "아직 등록된 완주 기록이 없습니다.\n최종 장애물 달리기 완주 후 '리더보드에 저장'을 눌러 등록해 보세요.",
                12, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.35f);
        }
        else
        {
            for (int i = 0; i < entries.Count; i++)
            {
                int rank = i + 1;
                var entry = entries[i];
                var card = RoundedBox(leaderboardListContent, $"LbCard_{rank}", UiKit.CardBg);
                UiKit.AddBorder(card, rank == 1 ? new Color(.88f, .70f, .28f, .55f) : UiKit.CardBorder);
                card.gameObject.AddComponent<RectMask2D>();
                Vertical(card, 5, 10);

                // 1행: 순위 + 기록 이름(긴 이름 자동 줄바꿈 확장) + 완주 시간
                var topRow = Rect(card, "TopRow");
                var topHlg = topRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                topHlg.spacing = 6;
                topHlg.childControlWidth = topHlg.childControlHeight = true;
                topHlg.childForceExpandWidth = topHlg.childForceExpandHeight = false;
                topHlg.childAlignment = TextAnchor.UpperLeft;
                var topLe = topRow.gameObject.AddComponent<LayoutElement>();
                topLe.minHeight = 20f;
                topLe.flexibleHeight = 0f;

                Color rankCol = rank == 1 ? new Color(.98f, .82f, .36f)
                    : rank == 2 ? new Color(.80f, .84f, .90f)
                    : rank == 3 ? new Color(.85f, .60f, .40f)
                    : muted;
                UiKit.CreateCrispText(topRow, font, $"#{rank}", 13, 20f, rankCol, TextAnchor.UpperLeft,
                    bold: true, fillParent: false, flexibleWidth: 0f, autoWidth: true);
                UiKit.CreateCrispText(topRow, font, entry.recordName, 13, 0f, ink, TextAnchor.UpperLeft,
                    bold: true, fillParent: false, flexibleWidth: 1f, lineSpacing: 1.2f);
                UiKit.CreateCrispText(topRow, font, $"{entry.timeSeconds:F2}초", 13, 20f,
                    new Color(.56f, .90f, .73f), TextAnchor.UpperRight,
                    bold: true, fillParent: false, flexibleWidth: 0f, autoWidth: true);

                // 2행: 캐릭터 · 코스 · 거리 · 충돌 · 점프
                string charTxt = entry.character == CharacterKind.Human ? "사람" : "테크뇽";
                Label(card,
                    $"{charTxt} · {entry.courseName} · 거리 {entry.distance:F2} · 충돌 {entry.collisions}회 · 점프 {entry.jumpSummary}",
                    11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.22f);

                // 3행: 걷기/점프/길찾기 조합
                Label(card,
                    $"걷기: {entry.walkLabel}  /  점프: {entry.jumpLabel}\n길찾기: {entry.navLabel}",
                    11, 0, UiKit.Subtle, TextAnchor.UpperLeft, lineSpacing: 1.22f);

                // 4행: 모델 불러오기 + 삭제 버튼
                var actRow = Rect(card, "ActRow");
                var actHlg = actRow.gameObject.AddComponent<HorizontalLayoutGroup>();
                actHlg.spacing = 6;
                actHlg.childControlWidth = actHlg.childControlHeight = true;
                actHlg.childForceExpandWidth = false;
                actHlg.childForceExpandHeight = true;
                var actLe = actRow.gameObject.AddComponent<LayoutElement>();
                actLe.minHeight = actLe.preferredHeight = 28f;
                actLe.flexibleHeight = 0f;

                var loadBtn = MakeButton(actRow, "모델 불러오기", () =>
                {
                    string feedback = app.LoadModelsFromLeaderboard(entry);
                    leaderboardStatusText.text = feedback;
                    leaderboardStatusText.color = new Color(.78f, .88f, 1f);
                    RebuildLayout(leaderboardWindow);
                }, false, 28, fontSizeOverride: 12);
                UiKit.StyleButton(loadBtn, false, customBase: new Color(.19f, .28f, .42f, 1f));
                loadBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;

                var delBtn = MakeButton(actRow, "삭제", () =>
                {
                    ModelLibrary.DeleteLeaderboardEntry(entry.id);
                    leaderboardStatusText.text = $"'{entry.recordName}' 기록을 삭제했습니다.";
                    leaderboardStatusText.color = muted;
                    RefreshLeaderboardWindow();
                }, false, 28, fontSizeOverride: 12);
                UiKit.StyleButton(delBtn, false, customBase: new Color(.36f, .16f, .18f, 1f));
                var delLe = delBtn.GetComponent<LayoutElement>();
                delLe.minWidth = delLe.preferredWidth = 52f;
                delLe.flexibleWidth = 0f;
            }
        }

        RebuildLayout(leaderboardListContent);
        RebuildLayout(leaderboardWindow);
        var sr = leaderboardListContent.GetComponentInParent<ScrollRect>();
        if (sr != null)
        {
            sr.StopMovement();
            sr.content.anchoredPosition = Vector2.zero;
        }
    }
}
