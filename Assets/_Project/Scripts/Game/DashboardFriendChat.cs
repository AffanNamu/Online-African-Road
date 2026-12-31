using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ARO.Backend;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.UI;

namespace ARO.Game
{
    /// <summary>
    /// The conversation with one friend, opened with Message on the Friends page. The lines live on the server (send_friend_message, list_friend_messages): a friend who is offline reads them later.
    /// The friend's line can be touched to report it. While the window is open it looks for new lines, less often the longer nobody writes.
    /// </summary>
    public sealed partial class DashboardScreen
    {
        const float FcW = 860, FcH = 860, FcX = 960 - FcW / 2, FcY = 540 - FcH / 2, FcLines = 660;
        PersonCard _fcCard; readonly List<FriendLine> _fc = new List<FriendLine>(); RectTransform _fcHost; InputField _fcField; LoadState _fcState; string _fcError, _fcDraft = "";
        float _fcNext, _fcQuiet; long _fcRead; bool _fcBusy, _fcStick;

        async Task LoadFriendChats()
        {
            bool could = _svc.Friends.CanWrite; var r = await _svc.Friends.LoadChats(); if (this == null) return;
            if (r.Ok || could != _svc.Friends.CanWrite) Debug.Log($"[Friends] chats ok={r.Ok} unread={(r.Ok && r.Value.items != null ? r.Value.items.Sum(c => c.unread) : 0)}");
            if (_page == Page.Friends) RefreshFriendsIfChanged();
        }

        void FriUnread(Transform host, int n, float x, float y)
        {
            string s = FriendChatRules.Badge(n); if (s.Length == 0) return;
            Ui.Rounded(host, "Unread", Gold, x - 8, y, 30, 24, 12); Ui.Label(host, s, "ExtraBold", 15, Ink, x - 8, y + 2, 30, 20, TextAnchor.UpperCenter);
        }

        void OpenFriendChat(PersonCard c)
        {
            if (_fcCard == null || _fcCard.Id != c.Id) { _fc.Clear(); _fcRead = 0; _fcDraft = ""; _fcState = LoadState.Loading; }
            _fcCard = c; _fcStick = true; _fcQuiet = Time.unscaledTime; BuildFriendChat(); _ = LoadFriendLines();
            Debug.Log("[Friends] chat opened with " + c.Username);
        }

        void BuildFriendChat()
        {
            var c = _fcCard; var m = OpenModal(c.Name, FcW, FcH);
            var st = Ui.Label(m, c.Online ? "Online" : "Offline. They read it when they are back.", "SemiBold", 17, c.Online ? Brand.Good : Muted, FcX + 28, FcY + 60, 600, 24); st.name = "FcStatus";
            _fcHost = Ui.Box(m, "FcLines", 0, 0, 1920, 1080); BuildFriendLines();
            _fcField = DialogInput(m, "Fri_Chat_Input", FcX + 28, FcY + FcH - 74, FcW - 56 - 132, "Write to " + c.Name + "...", _fcDraft, FriendChatRules.MaxLength);
            _fcField.onValueChanged.AddListener(v => _fcDraft = v); _fcField.onEndEdit.AddListener(_ => { if (EnterKey()) SendFriendLine(); });
            ModalButton(m, "Btn_FriChatSend", FcX + FcW - 28 - 120, FcY + FcH - 74, 120, "Send", Gold, Ink, SendFriendLine);
        }

        void BuildFriendLines()
        {
            var m = _fcHost; if (m == null) return; const float x0 = FcX + 20, y0 = FcY + 96, w = FcW - 40;
            for (int i = m.childCount - 1; i >= 0; i--) Destroy(m.GetChild(i).gameObject);
            _areas.RemoveAll(a => a.Name == "fri_chat" || a.View == null);
            if (_fc.Count == 0)
            {
                string t = _fcState == LoadState.Loading ? "Loading..." : _fcState == LoadState.Unavailable ? "Could not load the messages." : "No messages yet. Say hello!";
                Ui.Label(m, t, "SemiBold", 21, Muted, x0, y0 + 250, w, 30, TextAnchor.UpperCenter); if (_fcState == LoadState.Unavailable) Ui.Paragraph(m, _fcError ?? "", "Regular", 17, Soft, x0 + 100, y0 + 290, w - 200, 60, TextAnchor.UpperCenter); return;
            }
            const float max = 560; var today = DateTime.Now; var size = new List<Vector2>(); var day = new List<string>(); var clock = new List<string>(); float total = 8; DateTime? before = null;
            foreach (var l in _fc)
            {
                var probe = Ui.Paragraph(m, ChatText.Clean(l.body, FriendChatRules.MaxLength), "Regular", 20, White, 0, 0, max, 20); probe.supportRichText = false; float pw = Mathf.Min(max, probe.preferredWidth + 2f), ph = probe.preferredHeight; Destroy(probe.gameObject);
                bool known = TimeText.TryParse(l.created_at, out var at); string d = known ? FriendChatRules.DayLine(before, at.LocalDateTime, today) : ""; if (known) before = at.LocalDateTime;
                day.Add(d); clock.Add(known ? at.LocalDateTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : ""); size.Add(new Vector2(Mathf.Max(pw, 92f) + 36, ph + 44)); total += (d.Length > 0 ? 38 : 0) + ph + 44 + 10;
            }
            float top = Mathf.Max(0f, FcLines - total);      // a short conversation stands at the bottom, beside the place where one writes
            var prev = _stage; _stage = m; var area = MakeScroll("fri_chat", x0, y0, w, FcLines, Mathf.Max(total, FcLines)); _stage = prev; var host = area.Content; float y = top + 4;
            for (int i = 0; i < _fc.Count; i++)
            {
                var l = _fc[i]; if (day[i].Length > 0) { Ui.Label(host, day[i], "SemiBold", 15, Muted, 0, y + 8, w, 22, TextAnchor.UpperCenter); y += 38; }
                float bw = size[i].x, bh = size[i].y, bx = l.mine ? w - 20 - bw : 8;
                if (l.mine) Ui.Outlined(host, "Mine", new Color(Gold.r * 0.24f, Gold.g * 0.24f, Gold.b * 0.24f, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.45f), bx, y, bw, bh, 18, 1.4f); else Ui.Rounded(host, "Theirs", new Color(0.13f, 0.145f, 0.185f), bx, y, bw, bh, 18);
                var t = Ui.Paragraph(host, ChatText.Clean(l.body, FriendChatRules.MaxLength), "Regular", 20, White, bx + 18, y + 10, bw - 36, bh - 40); t.supportRichText = false; t.verticalOverflow = VerticalWrapMode.Overflow;
                Ui.Label(host, clock[i] + (l.mine && l.id <= _fcRead ? "  Read" : ""), "SemiBold", 13, l.mine && l.id <= _fcRead ? Gold : Muted, bx + 18, y + bh - 25, bw - 36, 18, l.mine ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
                if (!l.mine) { var line = l; Ui.Click(host, "Btn_FriLine_" + l.id, bx, y, bw, bh, () => OpenFriendLineDialog(line)); }
                y += bh + 10;
            }
            if (_fcStick) _scrollPos["fri_chat"] = area.Max; RestoreScroll(area); MarkTargetsDirty();
        }

        void OpenFriendLineDialog(FriendLine l)
        {
            var c = _fcCard; var m = OpenModal("Message from " + c.Name, 700, 380); const float x0 = 610, y0 = 350;
            Ui.Outlined(m, "LineBox", CardFill, new Color(1, 1, 1, 0.1f), x0 + 28, y0 + 74, 644, 96, 12, 1.2f);
            var t = Ui.Paragraph(m, ChatText.Clean(l.body, FriendChatRules.MaxLength), "Regular", 18, new Color(0.9f, 0.92f, 0.95f), x0 + 44, y0 + 84, 612, 78); t.supportRichText = false; t.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Label(m, "Report this message for:", "SemiBold", 17, Soft, x0 + 28, y0 + 188, 400, 24); float cx = x0 + 28;
            foreach (var reason in new[] { ("spam", "Spam"), ("abuse", "Abuse"), ("harassment", "Harassment"), ("other", "Other") })
            { string code = reason.Item1; cx += ModalChip(m, "Btn_FriReport_" + code, cx, y0 + 218, reason.Item2, false, () => _ = ReportFriendLine(l, code), 150) + 14; }
            ModalButton(m, "Btn_FriLineBack", x0 + 28, y0 + 300, 644, "Back to the messages", new Color(1, 1, 1, 0.12f), White, BuildFriendChat);
        }

        async Task ReportFriendLine(FriendLine l, string reason)
        {
            if (_fcBusy) return; _fcBusy = true; var r = await _svc.Friends.ReportLine(l.id, reason); if (this == null) return; _fcBusy = false;
            Debug.Log($"[Friends] report line={l.id} reason={reason} ok={r.Ok}" + (r.Ok ? "" : " error=" + r.ErrorCode));
            Toast(r.Ok ? "Report received. You will not see that message any more." : r.UserMessage, 4f); if (r.Ok) _fc.RemoveAll(x => x.id == l.id); if (_modal != null && _fcCard != null) BuildFriendChat();
        }

        void SendFriendLine()
        {
            if (_fcCard == null || _fcField == null || _fcBusy) return; string body = ChatText.Clean(_fcField.text, FriendChatRules.MaxLength); if (body.Length == 0) return;
            _fcField.text = ""; _fcDraft = ""; _ = WriteFriendLine(_fcCard, body);
        }

        async Task WriteFriendLine(PersonCard c, string body)
        {
            _fcBusy = true; var r = await _svc.Friends.Write(c.Id, body); if (this == null) return; _fcBusy = false;
            Debug.Log($"[Friends] message to {c.Username} ok={r.Ok}" + (r.Ok ? " id=" + r.Value.id : " error=" + r.ErrorCode));
            if (_fcCard == null || _fcCard.Id != c.Id) return;
            if (!r.Ok) { Toast("Not sent. " + r.UserMessage, 5f); if (_fcDraft.Length == 0 && _fcField != null) _fcField.text = _fcDraft = body; return; }      // what was written is not lost
            _fcQuiet = Time.unscaledTime; _fcStick = true; await LoadFriendLines(); if (_fcField != null) _fcField.ActivateInputField();
        }

        bool _fcLoading;
        async Task LoadFriendLines()
        {
            if (_fcLoading || _fcCard == null) return; _fcLoading = true; var c = _fcCard;
            var r = await _svc.Friends.Lines(c.Id, _fc.Count > 0 ? _fc[_fc.Count - 1].id : 0); if (this == null) return; _fcLoading = false;
            if (_fcCard == null) return; if (_fcCard.Id != c.Id) { _ = LoadFriendLines(); return; }
            var was = _fcState; bool changed = false; _fcState = r.Ok ? LoadState.Ready : _fc.Count > 0 ? LoadState.Ready : LoadState.Unavailable; _fcError = r.Ok ? null : r.UserMessage;
            if (r.Ok && r.Value.items != null)
            {
                if (r.Value.read_to != _fcRead) { _fcRead = r.Value.read_to; changed = true; }
                var fresh = FriendChatRules.Fresh(_fc, r.Value.items, l => l.id); if (fresh.Count > 0) { _fc.AddRange(fresh); if (_fc.Count > 200) _fc.RemoveRange(0, _fc.Count - 200); _fcQuiet = Time.unscaledTime; changed = true; Debug.Log($"[Friends] lines={_fc.Count} new={fresh.Count}"); }
            }
            _fcNext = Time.unscaledTime + FriendChatRules.NextLook(Time.unscaledTime - _fcQuiet);
            if ((changed || was != _fcState) && _modal != null && _fcHost != null) BuildFriendLines();
        }

        void FriendChatUpdate(float now)
        {
            if (_fcCard == null) return;
            if (_modal == null) { _fcCard = null; _fcField = null; _fcHost = null; _ = LoadFriendChats(); return; }      // closed with x, Escape or a touch beside it
            var a = _areas.FirstOrDefault(x => x.Name == "fri_chat" && x.View != null); if (a != null) _fcStick = a.Pos >= a.Max - 8f;
            if (now > _fcNext && !_fcLoading && _fcHost != null) _ = LoadFriendLines();
        }
    }
}
