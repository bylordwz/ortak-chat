'use strict';
// Anonymous read-only Twitch chat reader via public IRC WebSocket + 7TV/BTTV emotes.
const WS_URL = 'wss://irc-ws.chat.twitch.tv:443';

function normalizeChannel(raw) {
  let s = String(raw || '').trim();
  if (!s) return '';
  if (/^(?:https?:\/\/)?(?:www\.|m\.)?twitch\.tv\//i.test(s)) {
    s = s.replace(/^(?:https?:\/\/)?(?:www\.|m\.)?twitch\.tv\//i, '').split(/[/?#]/)[0];
  }
  s = s.replace(/^[@#]/, '').toLowerCase();
  return /^[a-z0-9_]{2,25}$/.test(s) ? s : '';
}

function unescapeTag(val) {
  return String(val || '')
    .replace(/\\s/g, ' ')
    .replace(/\\:/g, ';')
    .replace(/\\\\/g, '\\')
    .replace(/\\r/g, '')
    .replace(/\\n/g, ' ');
}

function parseTags(rawTags) {
  const map = {};
  if (!rawTags) return map;
  for (const part of rawTags.split(';')) {
    const eq = part.indexOf('=');
    if (eq > 0) map[part.slice(0, eq)] = unescapeTag(part.slice(eq + 1));
  }
  return map;
}

function parseIrcLine(line) {
  let s = line;
  let tags = {};
  if (s.startsWith('@')) {
    const sp = s.indexOf(' ');
    if (sp < 0) return null;
    tags = parseTags(s.slice(1, sp));
    s = s.slice(sp + 1);
  }
  let prefix = '';
  if (s.startsWith(':')) {
    const sp = s.indexOf(' ');
    if (sp < 0) return null;
    prefix = s.slice(1, sp);
    s = s.slice(sp + 1);
  }
  const trailingIdx = s.indexOf(' :');
  let trailing = '';
  if (trailingIdx >= 0) {
    trailing = s.slice(trailingIdx + 2);
    s = s.slice(0, trailingIdx);
  }
  const parts = s.trim().split(/\s+/);
  const command = parts[0] || '';
  const params = parts.slice(1);
  const channel = (params[0] || '').replace(/^#/, '').toLowerCase();
  const login = prefix.includes('!') ? prefix.split('!')[0].toLowerCase() : '';
  return { tags, prefix, login, command, params, channel, trailing };
}

function extractTwitchNativeEmotes(tagsEmotes, text, outMap) {
  if (!tagsEmotes || !text) return;
  const chars = Array.from(text);
  for (const group of tagsEmotes.split('/')) {
    const colon = group.indexOf(':');
    if (colon <= 0) continue;
    const id = group.slice(0, colon);
    const firstRange = group.slice(colon + 1).split(',')[0];
    const dash = firstRange ? firstRange.indexOf('-') : -1;
    if (!id || dash <= 0) continue;
    const start = Number(firstRange.slice(0, dash));
    const end = Number(firstRange.slice(dash + 1));
    if (!Number.isInteger(start) || !Number.isInteger(end) || end < start || end >= chars.length) continue;
    const code = chars.slice(start, end + 1).join('');
    if (code && !outMap.has(code)) {
      outMap.set(code, `https://static-cdn.jtvnw.net/emoticons/v2/${encodeURIComponent(id)}/default/dark/2.0`);
    }
  }
}

function parseBadges(rawBadges, rawBadgeInfo) {
  let mod = false, level = 0;
  const tags = [];
  if (rawBadges) {
    for (const pair of rawBadges.split(',')) {
      const [name, ver] = pair.split('/');
      if (name === 'broadcaster' || name === 'moderator' || name === 'staff') mod = true;
      else if (name === 'vip' && !tags.includes('VIP')) tags.push('VIP');
      else if (name === 'founder' && !tags.includes('KURUCU')) tags.push('KURUCU');
      else if (name === 'subscriber') {
        const months = Number((rawBadgeInfo || '').match(/subscriber\/(\d+)/)?.[1] || ver) || 0;
        if (months > level) level = months;
      }
    }
  }
  return { mod, level, tags };
}

function parseMessagePacket(parsed, emoteDict, avatarLookup) {
  const { tags, login, command, channel, trailing } = parsed;
  if (!channel) return null;

  if (command === 'PRIVMSG') {
    let text = String(trailing || '').trim();
    if (!text) return null;
    if (text.startsWith('\u0001ACTION ') && text.endsWith('\u0001')) {
      text = text.slice(8, -1).trim();
    }
    const replyName = (tags['reply-parent-display-name'] || '').trim();
    if (replyName) {
      const handle = replyName.replace(/^@/, '').replace(/\s+/g, '_');
      if (handle && !text.toLowerCase().includes('@' + handle.toLowerCase())) {
        text = '@' + handle + ' ' + text;
      }
    }

    const user = (tags['display-name'] || login || 'İzleyici').trim();
    const userKey = (login || user).toLowerCase();
    const { mod, level, tags: userTags } = parseBadges(tags.badges, tags['badge-info']);
    const firstMsg = tags['first-msg'] === '1';
    if (firstMsg && !userTags.includes('İlk mesaj')) userTags.unshift('İlk mesaj');

    const emoteMap = new Map();
    extractTwitchNativeEmotes(tags.emotes, trailing, emoteMap);
    if (emoteDict) {
      for (const word of text.split(/\s+/)) {
        const url = emoteDict.get(word);
        if (url && !emoteMap.has(word)) emoteMap.set(word, url);
      }
    }
    const emotes = [...emoteMap.entries()].slice(0, 12).map(([code, url]) => ({ code, url }));
    const words = text.split(/\s+/).filter(Boolean);
    const allEmotes = words.length > 0 && words.every(w => emoteMap.has(w));
    let media = '', mediaKind = '';
    if (allEmotes && emotes.length === 1) {
      media = emotes[0].url;
      mediaKind = 'gif';
      text = '';
    }

    const bits = Number(tags.bits) || 0;
    const id = tags.id ? 'tw-' + tags.id : 'tw-' + Date.now() + '-' + Math.random().toString(36).slice(2, 7);
    const avatar = avatarLookup ? (avatarLookup(userKey) || '') : '';

    return {
      row: {
        platform: 'twitch',
        kind: bits > 0 ? 'gift' : 'chat',
        id,
        user,
        text: bits > 0 ? `🎁 ${bits} Bit${text ? ' — ' + text : ''}` : text,
        level,
        mod,
        firstMsg,
        tags: userTags.slice(0, 3),
        emotes,
        avatar,
        media,
        mediaKind,
        mediaPending: false
      },
      avatarLogin: !avatar && /^[a-z0-9_]{2,25}$/.test(userKey) ? userKey : ''
    };
  }

  if (command === 'USERNOTICE') {
    const msgId = tags['msg-id'] || '';
    const user = (tags['display-name'] || tags.login || 'İzleyici').trim();
    const userKey = (tags.login || user).toLowerCase();
    const { mod, level, tags: userTags } = parseBadges(tags.badges, tags['badge-info']);
    let giftText = '';
    if (msgId === 'sub' || msgId === 'resub') {
      const mo = Number(tags['msg-param-cumulative-months']) || 1;
      const body = String(trailing || '').trim();
      giftText = `🎁 Abone oldu${mo > 1 ? ` (${mo} ay)` : ''}${body ? ' — ' + body : ''}`;
    } else if (msgId === 'subgift' || msgId === 'anonsubgift') {
      const recip = tags['msg-param-recipient-display-name'] || tags['msg-param-recipient-user-name'] || '';
      giftText = `🎁 ${recip ? recip + ' için abonelik hediye etti' : 'Abonelik hediye etti'}`;
    } else if (msgId === 'submysterygift') {
      const cnt = Number(tags['msg-param-mass-gift-count']) || 1;
      giftText = `🎁 ${cnt} abonelik hediye etti`;
    } else if (msgId === 'raid') {
      const viewers = Number(tags['msg-param-viewerCount']) || 1;
      giftText = `🎁 ${viewers} izleyiciyle baskın yaptı!`;
    } else {
      return null;
    }
    const id = tags.id ? 'tw-u-' + tags.id : 'tw-u-' + Date.now() + '-' + Math.random().toString(36).slice(2, 7);
    const avatar = avatarLookup ? (avatarLookup(userKey) || '') : '';
    return {
      row: {
        platform: 'twitch', kind: 'gift', id, user, text: giftText,
        level, mod, tags: userTags.slice(0, 3), emotes: [], avatar,
        media: '', mediaKind: '', mediaPending: false
      },
      avatarLogin: !avatar && /^[a-z0-9_]{2,25}$/.test(userKey) ? userKey : ''
    };
  }

  return null;
}

function build7tvUrl(host) {
  if (!host?.url || !Array.isArray(host.files)) return '';
  const base = host.url.startsWith('//') ? 'https:' + host.url : host.url;
  const pick = host.files.find(f => f.name === '2x.webp')
    || host.files.find(f => f.name === '2x.avif')
    || host.files.find(f => f.name === '1x.webp')
    || host.files[0];
  return pick?.name ? `${base}/${pick.name}` : '';
}

function init(push, report, onAvatar, remove) {
  const wanted = new Set();
  const channelStatus = new Map();
  const channelEmotes = new Map(); // channel -> Map(code -> url)
  const roomIdsLoaded = new Set();
  const globalEmotes = new Map();
  const avatarCache = new Map();
  const avatarPending = new Map();
  const avatarQueue = [];
  let ws = null, reconnectTimer = null, pingTimer = null, backoff = 4000, closed = false;
  let globalLoaded = false, activeAvatarFetch = 0;

  function setStatus(ch, st) {
    if (!wanted.has(ch)) return;
    if (channelStatus.get(ch) !== st) {
      channelStatus.set(ch, st);
      report(ch, st);
    }
  }

  function pumpAvatars() {
    while (activeAvatarFetch < 2 && avatarQueue.length > 0) {
      const login = avatarQueue.shift();
      activeAvatarFetch++;
      fetch('https://api.ivr.fi/v2/twitch/user?login=' + encodeURIComponent(login), {
        signal: AbortSignal.timeout(8000)
      })
        .then(r => (r.ok ? r.json() : null))
        .then(arr => {
          const pic = Array.isArray(arr) && arr[0]?.logo && /^https:\/\//i.test(arr[0].logo) ? arr[0].logo : '';
          if (avatarCache.size > 400) avatarCache.delete(avatarCache.keys().next().value);
          avatarCache.set(login, pic);
          const waiters = avatarPending.get(login) || [];
          avatarPending.delete(login);
          if (pic && onAvatar) {
            for (const msgId of waiters) onAvatar(msgId, pic, null);
          }
        })
        .catch(() => {
          avatarCache.set(login, '');
          avatarPending.delete(login);
        })
        .finally(() => { activeAvatarFetch--; pumpAvatars(); });
    }
  }

  function requestAvatar(login, msgId) {
    if (!login || !msgId || avatarCache.has(login)) return;
    const waiters = avatarPending.get(login);
    if (waiters) { if (waiters.length < 10) waiters.push(msgId); return; }
    avatarPending.set(login, [msgId]);
    avatarQueue.push(login);
    pumpAvatars();
  }

  async function loadGlobals() {
    if (globalLoaded) return;
    globalLoaded = true;
    try {
      const [bttv, stv] = await Promise.all([
        fetch('https://api.betterttv.net/3/cached/emotes/global', { signal: AbortSignal.timeout(8000) }).then(r => r.ok ? r.json() : []),
        fetch('https://7tv.io/v3/emote-sets/global', { signal: AbortSignal.timeout(8000) }).then(r => r.ok ? r.json() : null)
      ]);
      if (Array.isArray(bttv)) {
        for (const e of bttv) if (e?.code && e?.id) globalEmotes.set(e.code, `https://cdn.betterttv.net/emote/${e.id}/2x`);
      }
      if (Array.isArray(stv?.emotes)) {
        for (const e of stv.emotes) {
          const url = build7tvUrl(e?.data?.host);
          if (e?.name && url) globalEmotes.set(e.name, url);
        }
      }
    } catch {}
  }

  async function loadChannelEmotes(ch, roomId) {
    if (!roomId || roomIdsLoaded.has(ch + ':' + roomId)) return;
    roomIdsLoaded.add(ch + ':' + roomId);
    const map = new Map(globalEmotes);
    try {
      const [stv, bttv] = await Promise.all([
        fetch(`https://7tv.io/v3/users/twitch/${encodeURIComponent(roomId)}`, { signal: AbortSignal.timeout(8000) }).then(r => r.ok ? r.json() : null),
        fetch(`https://api.betterttv.net/3/cached/users/twitch/${encodeURIComponent(roomId)}`, { signal: AbortSignal.timeout(8000) }).then(r => r.ok ? r.json() : null)
      ]);
      if (Array.isArray(stv?.emote_set?.emotes)) {
        for (const e of stv.emote_set.emotes) {
          const url = build7tvUrl(e?.data?.host);
          if (e?.name && url) map.set(e.name, url);
        }
      }
      for (const list of [bttv?.channelEmotes, bttv?.sharedEmotes]) {
        if (Array.isArray(list)) {
          for (const e of list) if (e?.code && e?.id) map.set(e.code, `https://cdn.betterttv.net/emote/${e.id}/2x`);
        }
      }
    } catch {}
    channelEmotes.set(ch, map);
  }

  function ensureSocket() {
    if (closed || !wanted.size) return;
    if (ws && (ws.readyState === WebSocket.OPEN || ws.readyState === WebSocket.CONNECTING)) return;
    loadGlobals();
    for (const ch of wanted) setStatus(ch, 'waiting');
    const sock = ws = new WebSocket(WS_URL);

    sock.addEventListener('open', () => {
      if (sock !== ws || closed) return;
      backoff = 4000;
      sock.send('PASS SCHMOOPIIE');
      sock.send('NICK justinfan' + (10000 + Math.floor(Math.random() * 80000)));
      sock.send('CAP REQ :twitch.tv/tags twitch.tv/commands');
      for (const ch of wanted) sock.send('JOIN #' + ch);
      clearInterval(pingTimer);
      pingTimer = setInterval(() => {
        if (sock.readyState === WebSocket.OPEN) {
          try { sock.send('PING :ortak'); } catch {}
        }
      }, 45000);
    });

    sock.addEventListener('message', ev => {
      if (sock !== ws || closed) return;
      for (const rawLine of String(ev.data).split('\r\n')) {
        if (!rawLine) continue;
        if (rawLine.startsWith('PING')) {
          try { sock.send('PONG ' + rawLine.slice(5)); } catch {}
          continue;
        }
        const parsed = parseIrcLine(rawLine);
        if (!parsed) continue;
        if (parsed.command === 'ROOMSTATE' && wanted.has(parsed.channel)) {
          setStatus(parsed.channel, 'live');
          if (parsed.tags['room-id']) loadChannelEmotes(parsed.channel, parsed.tags['room-id']);
        } else if(parsed.command==='CLEARMSG'&&wanted.has(parsed.channel)&&parsed.tags['target-msg-id']){
          remove?.('tw-'+parsed.tags['target-msg-id']);
        } else if ((parsed.command === 'PRIVMSG' || parsed.command === 'USERNOTICE') && wanted.has(parsed.channel)) {
          setStatus(parsed.channel, 'live');
          const dict = channelEmotes.get(parsed.channel) || globalEmotes;
          const res = parseMessagePacket(parsed, dict, l => avatarCache.get(l) || '');
          if (res) {
            push({...res.row,channel:parsed.channel,userId:parsed.tags['user-id']});
            if (res.avatarLogin) requestAvatar(res.avatarLogin, res.row.id);
          }
        }
      }
    });

    const handleClose = () => {
      if (sock !== ws) return;
      clearInterval(pingTimer);
      ws = null;
      if (closed || !wanted.size) return;
      for (const ch of wanted) setStatus(ch, 'offline');
      clearTimeout(reconnectTimer);
      reconnectTimer = setTimeout(() => { reconnectTimer = null; ensureSocket(); }, backoff);
      backoff = Math.min(45000, backoff * 2);
    };
    sock.addEventListener('close', handleClose);
    sock.addEventListener('error', () => { try { sock.close(); } catch {} });
  }

  return {
    sync(accounts) {
      const next = new Set(accounts);
      for (const ch of [...wanted]) {
        if (!next.has(ch)) {
          wanted.delete(ch);
          channelStatus.delete(ch);
          if (ws?.readyState === WebSocket.OPEN) {
            try { ws.send('PART #' + ch); } catch {}
          }
        }
      }
      for (const ch of next) {
        if (!wanted.has(ch)) {
          wanted.add(ch);
          setStatus(ch, 'waiting');
          if (ws?.readyState === WebSocket.OPEN) {
            try { ws.send('JOIN #' + ch); } catch {}
          }
        }
      }
      if (!wanted.size) {
        clearTimeout(reconnectTimer);
        clearInterval(pingTimer);
        if (ws) { try { ws.close(); } catch {} ws = null; }
      } else {
        ensureSocket();
      }
    }
  };
}

module.exports = { init, normalizeChannel, parseIrcLine, parseMessagePacket };
