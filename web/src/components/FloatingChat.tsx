import { useCallback, useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { Check, CheckCheck, Send, X } from 'lucide-react';
import { api, TOKEN_KEY } from '../lib/api';
import { useAuth } from '../context/AuthContext';
import { Avatar } from './Avatar';
import type { ChatMessageDto, ChatThreadDto } from '../types';

const API_BASE = import.meta.env.VITE_API_URL || 'http://localhost:5128';

const QUICK_CHIPS = [
  'Drink water 💧',
  "Don't skip snack",
  'Proud of you 💛',
  '2-min break?',
  'Miss you!',
];

export function FloatingChat() {
  const { user } = useAuth();
  const [open, setOpen] = useState(false);
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [unread, setUnread] = useState(0);
  const [draft, setDraft] = useState('');
  const [sending, setSending] = useState(false);
  const [connected, setConnected] = useState(false);

  // Floatable drag offset (clamped gently inside viewport)
  const [offset, setOffset] = useState<{ right: number; bottom: number }>({ right: 16, bottom: 84 });
  const dragRef = useRef<{ startX: number; startY: number; origR: number; origB: number; moved: boolean } | null>(null);
  const openRef = useRef(open);
  const endRef = useRef<HTMLDivElement | null>(null);
  openRef.current = open;

  const partnerName = user?.linkedPartnerName || (user?.role === 'CareAdmin' ? 'Companion' : 'Partner');
  const partnerAvatar = user?.linkedPartnerAvatarUrl;

  const loadHistory = useCallback(async () => {
    if (!user) return;
    try {
      const res = await api.get<ChatThreadDto>('/api/chat/messages');
      setMessages(res.messages);
      setUnread(res.unreadCount);
    } catch {
      // Quietly retry on next focus/reconnect
    }
  }, [user]);

  const markRead = useCallback(async () => {
    try {
      await api.post('/api/chat/read');
      setUnread(0);
      setMessages((prev) =>
        prev.map((m) => (m.senderUserId !== user?.id ? { ...m, isRead: true } : m))
      );
    } catch {
      // Non-fatal
    }
  }, [user?.id]);

  // Initial load + reload when returning to app
  useEffect(() => {
    if (!user) return;
    loadHistory();
    const onVis = () => {
      if (document.visibilityState === 'visible') loadHistory();
    };
    document.addEventListener('visibilitychange', onVis);
    return () => document.removeEventListener('visibilitychange', onVis);
  }, [user, loadHistory]);

  // Live SignalR WebSocket connection (with automatic reconnect)
  useEffect(() => {
    if (!user) return;
    const token = localStorage.getItem(TOKEN_KEY);
    if (!token) return;

    const conn = new signalR.HubConnectionBuilder()
      .withUrl(`${API_BASE}/hubs/chat`, {
        accessTokenFactory: () => localStorage.getItem(TOKEN_KEY) || '',
      })
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    conn.on('ReceiveMessage', (msg: ChatMessageDto) => {
      setMessages((prev) => {
        if (prev.some((m) => m.id === msg.id)) return prev;
        return [...prev, msg];
      });
      if (msg.senderUserId !== user.id) {
        if (openRef.current) {
          markRead();
        } else {
          setUnread((c) => c + 1);
        }
      }
    });

    conn.on('MessagesRead', (payload: { readByUserId: number }) => {
      if (payload.readByUserId !== user.id) {
        setMessages((prev) =>
          prev.map((m) => (m.senderUserId === user.id ? { ...m, isRead: true } : m))
        );
      }
    });

    conn.onreconnecting(() => setConnected(false));
    conn.onreconnected(() => {
      setConnected(true);
      loadHistory();
    });
    conn.onclose(() => setConnected(false));

    conn
      .start()
      .then(() => setConnected(true))
      .catch(() => setConnected(false));

    return () => {
      conn.stop().catch(() => {});
    };
  }, [user, loadHistory, markRead]);

  // Scroll to bottom & mark read when opened
  useEffect(() => {
    if (open) {
      endRef.current?.scrollIntoView({ behavior: 'smooth' });
      if (unread > 0) markRead();
    }
  }, [open, messages.length, unread, markRead]);

  if (!user) return null;

  const sendText = async (rawText: string) => {
    const body = rawText.trim();
    if (!body || sending) return;
    setDraft('');
    setSending(true);
    try {
      const saved = await api.post<ChatMessageDto>('/api/chat/messages', { body });
      setMessages((prev) => (prev.some((m) => m.id === saved.id) ? prev : [...prev, saved]));
    } catch {
      setDraft(body);
    } finally {
      setSending(false);
    }
  };

  // Drag handlers so the avatar bubble is truly floatable around the screen
  const onPointerDown = (e: React.PointerEvent) => {
    dragRef.current = {
      startX: e.clientX,
      startY: e.clientY,
      origR: offset.right,
      origB: offset.bottom,
      moved: false,
    };
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
  };

  const onPointerMove = (e: React.PointerEvent) => {
    const d = dragRef.current;
    if (!d) return;
    const dx = e.clientX - d.startX;
    const dy = e.clientY - d.startY;
    if (Math.abs(dx) > 5 || Math.abs(dy) > 5) d.moved = true;
    const maxR = Math.max(12, window.innerWidth - 72);
    const maxB = Math.max(12, window.innerHeight - 120);
    setOffset({
      right: Math.min(maxR, Math.max(12, d.origR - dx)),
      bottom: Math.min(maxB, Math.max(72, d.origB - dy)),
    });
  };

  const onPointerUp = () => {
    const wasMoved = dragRef.current?.moved;
    dragRef.current = null;
    if (!wasMoved) setOpen((o) => !o);
  };

  const fmtTime = (iso: string) => {
    try {
      return new Date(iso).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
    } catch {
      return '';
    }
  };

  return (
    <>
      {/* Expandable Floating Chat Window */}
      {open && (
        <div
          className="fixed z-50 w-[min(340px,calc(100vw-24px))] h-[420px] max-h-[68vh] duo-card flex flex-col overflow-hidden animate-pop-in"
          style={{ right: 12, bottom: Math.max(82, offset.bottom + 66) }}
        >
          {/* Header */}
          <div className="px-3.5 py-2.5 bg-sage-50 dark:bg-[#192A22] border-b-2 border-[#EDE4D8] flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 min-w-0">
              <div className="relative">
                <Avatar name={partnerName} url={partnerAvatar} size={34} tone="terra" />
                <span
                  title={connected ? 'Live SignalR connected' : 'Reconnecting (messages saved safely)'}
                  className={`absolute -bottom-0.5 -right-0.5 w-3 h-3 rounded-full border-2 border-white ${
                    connected ? 'bg-emerald-500' : 'bg-amberwarm-500'
                  }`}
                />
              </div>
              <div className="min-w-0">
                <div className="font-display font-bold text-sm text-ink truncate leading-tight">
                  {partnerName}
                </div>
                <div className="text-[10px] font-bold text-muted leading-tight">
                  {connected ? 'Live chat · Saved' : 'Saved · Reconnecting...'}
                </div>
              </div>
            </div>
            <button
              onClick={() => setOpen(false)}
              className="p-1.5 rounded-xl text-muted hover:bg-oat transition-colors"
              aria-label="Close chat"
            >
              <X className="w-4 h-4" />
            </button>
          </div>

          {/* Messages */}
          <div className="flex-1 overflow-y-auto px-3 py-3 space-y-2 bg-cream">
            {messages.length === 0 ? (
              <div className="h-full flex flex-col items-center justify-center text-center px-4 text-xs font-semibold text-muted">
                <Avatar name={partnerName} url={partnerAvatar} size={44} tone="terra" />
                <p className="mt-2">
                  Say hi to <strong className="text-ink">{partnerName}</strong>! Every message stays saved safely in your private room.
                </p>
              </div>
            ) : (
              messages.map((m) => {
                const mine = m.senderUserId === user.id;
                return (
                  <div key={m.id} className={`flex ${mine ? 'justify-end' : 'justify-start'}`}>
                    <div
                      className={`max-w-[82%] px-3 py-2 rounded-2xl text-xs font-semibold shadow-sm ${
                        mine
                          ? 'bg-sage-500 text-white rounded-br-md dark:bg-[#5EB087] dark:text-[#0B1610]'
                          : 'bg-white text-ink border border-[#E4DACB] rounded-bl-md'
                      }`}
                    >
                      <div className="whitespace-pre-wrap break-words leading-snug">{m.body}</div>
                      <div
                        className={`flex items-center justify-end gap-1 mt-0.5 text-[9px] font-bold ${
                          mine ? 'opacity-80' : 'text-muted'
                        }`}
                      >
                        <span>{fmtTime(m.sentAtUtc)}</span>
                        {mine &&
                          (m.isRead ? <CheckCheck className="w-3 h-3" /> : <Check className="w-3 h-3" />)}
                      </div>
                    </div>
                  </div>
                );
              })
            )}
            <div ref={endRef} />
          </div>

          {/* Quick Warm Chips */}
          <div className="px-2.5 pt-1.5 pb-1 flex gap-1 overflow-x-auto bg-white border-t border-[#EDE4D8]">
            {QUICK_CHIPS.map((chip) => (
              <button
                key={chip}
                type="button"
                onClick={() => sendText(chip)}
                className="shrink-0 px-2.5 py-1 rounded-full bg-oat text-[10px] font-extrabold text-ink hover:bg-sage-100 transition-colors"
              >
                {chip}
              </button>
            ))}
          </div>

          {/* Input */}
          <form
            onSubmit={(e) => {
              e.preventDefault();
              sendText(draft);
            }}
            className="p-2 bg-white flex items-center gap-1.5"
          >
            <input
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
              placeholder={`Message ${partnerName}...`}
              className="flex-1 rounded-2xl border-2 border-[#E4DACB] bg-cream px-3 py-1.5 text-xs font-semibold focus:outline-none focus:border-sage-500"
            />
            <button
              type="submit"
              disabled={!draft.trim() || sending}
              className="btn-duo-sage p-2 rounded-xl shrink-0"
              aria-label="Send message"
            >
              <Send className="w-4 h-4" />
            </button>
          </form>
        </div>
      )}

      {/* Draggable Floating Partner Avatar Bubble with Unread Count Badge on Top-Right */}
      <button
        type="button"
        onPointerDown={onPointerDown}
        onPointerMove={onPointerMove}
        onPointerUp={onPointerUp}
        style={{ right: offset.right, bottom: offset.bottom, touchAction: 'none' }}
        aria-label={`Open chat with ${partnerName}`}
        title={`Chat with ${partnerName} (drag to move)`}
        className="fixed z-50 rounded-full p-0.5 bg-sage-500 dark:bg-[#5EB087] shadow-lg active:scale-95 transition-transform cursor-grab active:cursor-grabbing"
      >
        <div className="relative rounded-full">
          <Avatar name={partnerName} url={partnerAvatar} size={52} tone="terra" />
          {/* Live status dot (bottom-left) */}
          <span
            className={`absolute bottom-0 left-0 w-3.5 h-3.5 rounded-full border-2 border-white ${
              connected ? 'bg-emerald-500' : 'bg-amberwarm-400'
            }`}
          />
          {/* Unread message count badge (1, 2, 3...) on RIGHT edge of partner icon */}
          {unread > 0 && (
            <span className="absolute -top-1 -right-1 min-w-[22px] h-[22px] px-1 rounded-full bg-terracotta-500 text-white border-2 border-white font-display font-bold text-[11px] flex items-center justify-center shadow animate-pop-in">
              {unread > 99 ? '99+' : unread}
            </span>
          )}
        </div>
      </button>
    </>
  );
}
