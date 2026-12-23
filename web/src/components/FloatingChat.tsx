import { useCallback, useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import {
  Check,
  CheckCheck,
  Mic,
  MicOff,
  Phone,
  PhoneOff,
  Send,
  Video,
  VideoOff,
  X,
} from 'lucide-react';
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

interface IncomingCallState {
  callerUserId: number;
  callerName: string;
  callerAvatarUrl?: string | null;
  callType: 'voice' | 'video';
  sdpOffer: string;
}

type CallStatus = 'idle' | 'calling' | 'ringing' | 'connected';

function buildIceServers(): RTCIceServer[] {
  const servers: RTCIceServer[] = [
    { urls: 'stun:stun.l.google.com:19302' },
    { urls: 'stun:stun1.l.google.com:19302' },
  ];
  const turnUrl = import.meta.env.VITE_TURN_URL;
  if (turnUrl) {
    servers.push({
      urls: turnUrl,
      username: import.meta.env.VITE_TURN_USER || undefined,
      credential: import.meta.env.VITE_TURN_CRED || undefined,
    });
  }
  return servers;
}

export function FloatingChat() {
  const { user } = useAuth();
  const [open, setOpen] = useState(false);
  const [messages, setMessages] = useState<ChatMessageDto[]>([]);
  const [unread, setUnread] = useState(0);
  const [draft, setDraft] = useState('');
  const [sending, setSending] = useState(false);
  const [connected, setConnected] = useState(false);

  // WebRTC call state (media stays strictly peer-to-peer — zero server storage!)
  const [callStatus, setCallStatus] = useState<CallStatus>('idle');
  const [callType, setCallType] = useState<'voice' | 'video'>('voice');
  const [incomingCall, setIncomingCall] = useState<IncomingCallState | null>(null);
  const [muted, setMuted] = useState(false);
  const [camOff, setCamOff] = useState(false);
  const [callSeconds, setCallSeconds] = useState(0);
  const [callError, setCallError] = useState<string | null>(null);
  const [localStreamState, setLocalStreamState] = useState<MediaStream | null>(null);
  const [remoteStreamState, setRemoteStreamState] = useState<MediaStream | null>(null);

  const hubRef = useRef<signalR.HubConnection | null>(null);
  const pcRef = useRef<RTCPeerConnection | null>(null);
  const localStreamRef = useRef<MediaStream | null>(null);
  const remoteAudioRef = useRef<HTMLAudioElement | null>(null);
  const remoteVideoRef = useRef<HTMLVideoElement | null>(null);
  const localVideoRef = useRef<HTMLVideoElement | null>(null);
  const pendingCandidatesRef = useRef<RTCIceCandidateInit[]>([]);
  const isCallerRef = useRef(false);
  const activeCallerIdRef = useRef<number | null>(null);
  const callStartRef = useRef<number | null>(null);
  const callTypeRef = useRef<'voice' | 'video'>('voice');

  // Floatable drag offset
  const [offset, setOffset] = useState<{ right: number; bottom: number }>({ right: 16, bottom: 84 });
  const dragRef = useRef<{ startX: number; startY: number; origR: number; origB: number; moved: boolean } | null>(null);
  const openRef = useRef(open);
  const endRef = useRef<HTMLDivElement | null>(null);
  openRef.current = open;
  callTypeRef.current = callType;

  const partnerName = user?.linkedPartnerName || (user?.role === 'CareAdmin' ? 'Companion' : 'Partner');
  const partnerAvatar = user?.linkedPartnerAvatarUrl;

  const loadHistory = useCallback(async () => {
    if (!user) return;
    try {
      const res = await api.get<ChatThreadDto>('/api/chat/messages');
      setMessages(res.messages);
      setUnread(res.unreadCount);
    } catch {
      // Quiet retry later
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

  const cleanupCall = useCallback(() => {
    pcRef.current?.close();
    pcRef.current = null;
    localStreamRef.current?.getTracks().forEach((t) => t.stop());
    localStreamRef.current = null;
    if (localVideoRef.current) localVideoRef.current.srcObject = null;
    if (remoteVideoRef.current) remoteVideoRef.current.srcObject = null;
    if (remoteAudioRef.current) remoteAudioRef.current.srcObject = null;
    pendingCandidatesRef.current = [];
    callStartRef.current = null;
    setCallStatus('idle');
    setIncomingCall(null);
    setLocalStreamState(null);
    setRemoteStreamState(null);
    setMuted(false);
    setCamOff(false);
    setCallSeconds(0);
  }, []);

  // Always attach local/remote MediaStreams AFTER video/audio elements mount (critical for iOS Safari!)
  useEffect(() => {
    if (localVideoRef.current && localStreamState) {
      localVideoRef.current.srcObject = localStreamState;
      localVideoRef.current.play().catch(() => {});
    }
  }, [localStreamState, callStatus, callType]);

  useEffect(() => {
    if (remoteVideoRef.current && remoteStreamState && callType === 'video') {
      remoteVideoRef.current.srcObject = remoteStreamState;
      remoteVideoRef.current.play().catch(() => {});
    }
    if (remoteAudioRef.current && remoteStreamState) {
      remoteAudioRef.current.srcObject = remoteStreamState;
      remoteAudioRef.current.play().catch(() => {});
    }
  }, [remoteStreamState, callStatus, callType]);

  const recordCallLog = useCallback(
    async (status: 'completed' | 'missed' | 'declined' | 'cancelled', durationSec: number) => {
      try {
        await api.post('/api/chat/calls', {
          callType: callTypeRef.current,
          status,
          durationSeconds: durationSec,
          callerUserId: activeCallerIdRef.current ?? user?.id,
        });
      } catch {
        // Non-fatal
      }
    },
    [user?.id]
  );

  // Live call timer
  useEffect(() => {
    if (callStatus !== 'connected') return;
    const id = window.setInterval(() => setCallSeconds((s) => s + 1), 1000);
    return () => window.clearInterval(id);
  }, [callStatus]);

  // Load history + refresh on tab focus
  useEffect(() => {
    if (!user) return;
    loadHistory();
    const onVis = () => {
      if (document.visibilityState === 'visible') loadHistory();
    };
    document.addEventListener('visibilitychange', onVis);
    return () => document.removeEventListener('visibilitychange', onVis);
  }, [user, loadHistory]);

  // SignalR connection for instant chat + WebRTC signaling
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

    hubRef.current = conn;

    conn.on('ReceiveMessage', (msg: ChatMessageDto) => {
      setMessages((prev) => (prev.some((m) => m.id === msg.id) ? prev : [...prev, msg]));
      if (msg.senderUserId !== user.id) {
        if (openRef.current) markRead();
        else setUnread((c) => c + 1);
      }
    });

    conn.on('MessagesRead', (payload: { readByUserId: number }) => {
      if (payload.readByUserId !== user.id) {
        setMessages((prev) =>
          prev.map((m) => (m.senderUserId === user.id ? { ...m, isRead: true } : m))
        );
      }
    });

    // --- WebRTC Signaling Events ---
    conn.on('IncomingCall', (data: IncomingCallState) => {
      if (pcRef.current) {
        conn.invoke('EndCall', 'busy').catch(() => {});
        return;
      }
      isCallerRef.current = false;
      activeCallerIdRef.current = data.callerUserId;
      setCallError(null);
      setCallType(data.callType);
      setIncomingCall(data);
      setCallStatus('ringing');
    });

    conn.on('CallAnswered', async (data: { sdpAnswer: string }) => {
      const pc = pcRef.current;
      if (!pc) return;
      try {
        await pc.setRemoteDescription(new RTCSessionDescription(JSON.parse(data.sdpAnswer)));
        for (const c of pendingCandidatesRef.current) {
          await pc.addIceCandidate(new RTCIceCandidate(c)).catch(() => {});
        }
        pendingCandidatesRef.current = [];
        callStartRef.current = Date.now();
        setCallStatus('connected');
      } catch {
        setCallError('Could not connect call.');
      }
    });

    conn.on('IceCandidate', async (data: { candidateJson: string }) => {
      try {
        const cand = JSON.parse(data.candidateJson) as RTCIceCandidateInit;
        if (pcRef.current && pcRef.current.remoteDescription) {
          await pcRef.current.addIceCandidate(new RTCIceCandidate(cand));
        } else {
          pendingCandidatesRef.current.push(cand);
        }
      } catch {
        // Ignore stale ICE
      }
    });

    conn.on('CallEnded', () => {
      cleanupCall();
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
      cleanupCall();
      conn.stop().catch(() => {});
      hubRef.current = null;
    };
  }, [user, loadHistory, markRead, cleanupCall]);

  useEffect(() => {
    if (open) {
      endRef.current?.scrollIntoView({ behavior: 'smooth' });
      if (unread > 0) markRead();
    }
  }, [open, messages.length, unread, markRead]);

  if (!user) return null;

  const createPeerConnection = (stream: MediaStream, type: 'voice' | 'video') => {
    const pc = new RTCPeerConnection({ iceServers: buildIceServers() });
    stream.getTracks().forEach((track) => pc.addTrack(track, stream));

    pc.onicecandidate = (e) => {
      if (e.candidate && hubRef.current) {
        hubRef.current.invoke('SendIceCandidate', JSON.stringify(e.candidate.toJSON())).catch(() => {});
      }
    };

    pc.ontrack = (e) => {
      const [remoteStream] = e.streams;
      if (!remoteStream) return;
      setRemoteStreamState(remoteStream);
    };

    pc.onconnectionstatechange = () => {
      if (pc.connectionState === 'connected' && !callStartRef.current) {
        callStartRef.current = Date.now();
        setCallStatus('connected');
      } else if (pc.connectionState === 'failed') {
        setCallError('Call failed — strict network/NAT may need a TURN relay.');
      }
    };

    pcRef.current = pc;
    return pc;
  };

  const startCall = async (type: 'voice' | 'video') => {
    if (!hubRef.current || !connected) {
      setCallError('Waiting for live connection — try again in a second.');
      return;
    }
    setCallError(null);
    setCallType(type);
    isCallerRef.current = true;
    activeCallerIdRef.current = user.id;

    try {
      let stream: MediaStream;
      try {
        stream = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video: type === 'video' ? { facingMode: 'user', width: { ideal: 640 }, height: { ideal: 480 } } : false,
        });
      } catch {
        // Fallback for strict iOS/Android camera constraint handling
        stream = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video: type === 'video',
        });
      }
      localStreamRef.current = stream;
      setLocalStreamState(stream);

      const pc = createPeerConnection(stream, type);
      const offer = await pc.createOffer();
      await pc.setLocalDescription(offer);

      setCallStatus('calling');
      await hubRef.current.invoke(
        'SendCallOffer',
        type,
        JSON.stringify(offer),
        user.displayName,
        user.avatarUrl || null
      );
    } catch {
      cleanupCall();
      setCallError('Please allow microphone/camera permission to place a call.');
    }
  };

  const answerCall = async () => {
    if (!incomingCall || !hubRef.current) return;
    setCallError(null);
    try {
      let stream: MediaStream;
      try {
        stream = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video:
            incomingCall.callType === 'video'
              ? { facingMode: 'user', width: { ideal: 640 }, height: { ideal: 480 } }
              : false,
        });
      } catch {
        stream = await navigator.mediaDevices.getUserMedia({
          audio: true,
          video: incomingCall.callType === 'video',
        });
      }
      localStreamRef.current = stream;
      setLocalStreamState(stream);

      const pc = createPeerConnection(stream, incomingCall.callType);
      await pc.setRemoteDescription(new RTCSessionDescription(JSON.parse(incomingCall.sdpOffer)));
      for (const c of pendingCandidatesRef.current) {
        await pc.addIceCandidate(new RTCIceCandidate(c)).catch(() => {});
      }
      pendingCandidatesRef.current = [];

      const answer = await pc.createAnswer();
      await pc.setLocalDescription(answer);
      await hubRef.current.invoke('SendCallAnswer', JSON.stringify(answer));

      callStartRef.current = Date.now();
      setIncomingCall(null);
      setCallStatus('connected');
    } catch {
      declineCall();
      setCallError('Microphone/camera permission denied.');
    }
  };

  const declineCall = async () => {
    await hubRef.current?.invoke('EndCall', 'declined').catch(() => {});
    if (incomingCall) await recordCallLog('declined', 0);
    cleanupCall();
  };

  const hangUp = async () => {
    const dur = callStartRef.current ? Math.floor((Date.now() - callStartRef.current) / 1000) : 0;
    const wasConnected = callStatus === 'connected';
    await hubRef.current?.invoke('EndCall', 'hangup').catch(() => {});
    if (isCallerRef.current || wasConnected) {
      await recordCallLog(wasConnected ? 'completed' : 'cancelled', dur);
    }
    cleanupCall();
  };

  const toggleMute = () => {
    const track = localStreamRef.current?.getAudioTracks()[0];
    if (track) {
      track.enabled = !track.enabled;
      setMuted(!track.enabled);
    }
  };

  const toggleCamera = () => {
    const track = localStreamRef.current?.getVideoTracks()[0];
    if (track) {
      track.enabled = !track.enabled;
      setCamOff(!track.enabled);
      if (track.enabled) localVideoRef.current?.play().catch(() => {});
    }
  };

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

  const fmtDur = (sec: number) =>
    `${String(Math.floor(sec / 60)).padStart(2, '0')}:${String(sec % 60).padStart(2, '0')}`;

  return (
    <>
      {/* Hidden audio element for remote WebRTC voice */}
      <audio ref={remoteAudioRef} autoPlay playsInline />

      {/* Incoming Call Banner (centered safely on ALL phones via flex wrapper!) */}
      {callStatus === 'ringing' && incomingCall && (
        <div className="fixed inset-x-3 top-4 z-[60] flex justify-center pointer-events-none">
          <div className="pointer-events-auto w-full max-w-sm duo-card p-4 border-sage-500 animate-pop-in space-y-3">
            <div className="flex items-center gap-3">
              <Avatar name={incomingCall.callerName} url={incomingCall.callerAvatarUrl} size={46} tone="terra" />
              <div className="min-w-0">
                <div className="font-display font-bold text-ink text-base truncate">{incomingCall.callerName}</div>
                <div className="text-xs font-bold text-sage-700">
                  Incoming {incomingCall.callType === 'video' ? 'video' : 'voice'} call · P2P encrypted
                </div>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-2">
              <button onClick={declineCall} className="btn-duo-blush py-2 text-xs">
                <PhoneOff className="w-4 h-4" /> Decline
              </button>
              <button onClick={answerCall} className="btn-duo-sage py-2 text-xs">
                {incomingCall.callType === 'video' ? <Video className="w-4 h-4" /> : <Phone className="w-4 h-4" />}
                Answer
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Active / Outgoing Call Overlay (Voice or Video — centered safely on ALL phones!) */}
      {(callStatus === 'calling' || callStatus === 'connected') && (
        <div className="fixed inset-x-3 top-4 z-[60] flex justify-center pointer-events-none">
          <div className="pointer-events-auto w-full max-w-sm duo-card p-4 border-sage-500 animate-pop-in space-y-3">
            {callType === 'video' ? (
              <div className="relative bg-black rounded-2xl overflow-hidden h-56 sm:h-60">
                <video
                  ref={remoteVideoRef}
                  autoPlay
                  playsInline
                  className="w-full h-full object-cover"
                />
                <video
                  ref={localVideoRef}
                  autoPlay
                  muted
                  playsInline
                  className="w-24 h-28 object-cover rounded-xl border-2 border-white absolute bottom-2 right-2 bg-[#16221C]"
                />
                {camOff && (
                  <div className="w-24 h-28 rounded-xl border-2 border-white absolute bottom-2 right-2 bg-[#16221C] flex items-center justify-center text-[10px] font-bold text-muted">
                    Cam off
                  </div>
                )}
              </div>
            ) : (
              <div className="flex items-center gap-3 py-1">
                <Avatar name={partnerName} url={partnerAvatar} size={50} tone="terra" />
                <div className="min-w-0">
                  <div className="font-display font-bold text-ink truncate">{partnerName}</div>
                  <div className="text-xs font-bold text-sage-700">
                    {callStatus === 'calling' ? 'Calling...' : `Connected · ${fmtDur(callSeconds)}`}
                  </div>
                </div>
              </div>
            )}

            {callType === 'video' && (
              <div className="text-center text-xs font-bold text-muted">
                {callStatus === 'calling' ? `Calling ${partnerName}...` : `Live · ${fmtDur(callSeconds)} · No recording`}
              </div>
            )}

            <div className="flex justify-center gap-3">
              <button onClick={toggleMute} className="btn-duo-soft p-2.5 rounded-full" title={muted ? 'Unmute' : 'Mute'}>
                {muted ? <MicOff className="w-4 h-4 text-blush-600" /> : <Mic className="w-4 h-4" />}
              </button>
              {callType === 'video' && (
                <button onClick={toggleCamera} className="btn-duo-soft p-2.5 rounded-full" title={camOff ? 'Camera on' : 'Camera off'}>
                  {camOff ? <VideoOff className="w-4 h-4 text-blush-600" /> : <Video className="w-4 h-4" />}
                </button>
              )}
              <button onClick={hangUp} className="btn-duo-blush px-5 py-2.5 rounded-full text-xs">
                <PhoneOff className="w-4 h-4" /> End
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Expandable Floating Chat Window */}
      {open && (
        <div
          className="fixed z-50 w-[min(340px,calc(100vw-24px))] h-[420px] max-h-[68vh] duo-card flex flex-col overflow-hidden animate-pop-in"
          style={{ right: 12, bottom: Math.max(82, offset.bottom + 66) }}
        >
          {/* Header with Voice & Video Call Buttons */}
          <div className="px-3 py-2.5 bg-sage-50 dark:bg-[#192A22] border-b-2 border-[#EDE4D8] flex items-center justify-between gap-2">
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
                  {connected ? 'Live · Saved' : 'Saved · Reconnecting'}
                </div>
              </div>
            </div>
            <div className="flex items-center gap-1 shrink-0">
              <button
                onClick={() => startCall('voice')}
                disabled={callStatus !== 'idle'}
                title="Free P2P Voice Call (nothing recorded)"
                className="p-1.5 rounded-xl text-sage-600 hover:bg-oat transition-colors"
              >
                <Phone className="w-4 h-4" />
              </button>
              <button
                onClick={() => startCall('video')}
                disabled={callStatus !== 'idle'}
                title="Free P2P Video Call (nothing recorded)"
                className="p-1.5 rounded-xl text-sage-600 hover:bg-oat transition-colors"
              >
                <Video className="w-4 h-4" />
              </button>
              <button
                onClick={() => setOpen(false)}
                className="p-1.5 rounded-xl text-muted hover:bg-oat transition-colors"
                aria-label="Close chat"
              >
                <X className="w-4 h-4" />
              </button>
            </div>
          </div>

          {callError && (
            <div className="px-3 py-1.5 bg-blush-100 text-blush-600 text-[11px] font-bold flex justify-between items-center">
              <span>{callError}</span>
              <button onClick={() => setCallError(null)}><X className="w-3 h-3" /></button>
            </div>
          )}

          {/* Messages */}
          <div className="flex-1 overflow-y-auto px-3 py-3 space-y-2 bg-cream">
            {messages.length === 0 ? (
              <div className="h-full flex flex-col items-center justify-center text-center px-4 text-xs font-semibold text-muted">
                <Avatar name={partnerName} url={partnerAvatar} size={44} tone="terra" />
                <p className="mt-2">
                  Say hi to <strong className="text-ink">{partnerName}</strong>! Chats & call logs stay saved safely; audio/video is never stored.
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
        title={`Chat & call ${partnerName} (drag to move)`}
        className="fixed z-50 rounded-full p-0.5 bg-sage-500 dark:bg-[#5EB087] shadow-lg active:scale-95 transition-transform cursor-grab active:cursor-grabbing"
      >
        <div className="relative rounded-full">
          <Avatar name={partnerName} url={partnerAvatar} size={52} tone="terra" />
          <span
            className={`absolute bottom-0 left-0 w-3.5 h-3.5 rounded-full border-2 border-white ${
              connected ? 'bg-emerald-500' : 'bg-amberwarm-400'
            }`}
          />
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
