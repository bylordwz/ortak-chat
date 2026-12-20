'use strict';
// Public YouTube live chat reader via InnerTube (no API key required).
const UA = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36';
const BASE_HEADERS = {
  'User-Agent': UA,
  'Accept-Language': 'tr-TR,tr;q=0.9,en-US;q=0.8,en;q=0.7',
  'Cookie': 'CONSENT=YES+cb'
};

function normalizeTarget(raw) {
  let s = String(raw || '').trim();
  if (!s) return '';
  try {
    if (/^https?:\/\//i.test(s) || /^(?:www\.|m\.)?(?:youtube\.com|youtu\.be)\//i.test(s)) {
      const u = new URL(/^https?:\/\//i.test(s) ? s : 'https://' + s);
      const host = u.hostname.toLowerCase();
      if (host === 'youtu.be') {
        const vid = u.pathname.replace(/^\/+/, '').split('/')[0];
        if (/^[a-zA-Z0-9_-]{11}$/.test(vid)) return 'v:' + vid;
      } else if (host.endsWith('youtube.com')) {
        const v = u.searchParams.get('v');
        if (v && /^[a-zA-Z0-9_-]{11}$/.test(v)) return 'v:' + v;
        const mLive = u.pathname.match(/^\/(?:live|embed|shorts)\/([a-zA-Z0-9_-]{11})/);
        if (mLive) return 'v:' + mLive[1];
        const mHandle = u.pathname.match(/^\/(@[a-zA-Z0-9_.-]{2,40})/);
        if (mHandle) return mHandle[1];
        const mChan = u.pathname.match(/^\/channel\/(UC[a-zA-Z0-9_-]{18,30})/);
        if (mChan) return mChan[1];
      }
      return '';
    }
  } catch { return ''; }
  if (/^v:[a-zA-Z0-9_-]{11}$/.test(s)) return s;
  if (/^UC[a-zA-Z0-9_-]{18,30}$/.test(s)) return s;
  if (/^@[a-zA-Z0-9_.-]{2,40}$/.test(s)) return s;
  if (/^[a-zA-Z0-9_.-]{2,40}$/.test(s)) return '@' + s;
  return '';
}

function extractRuns(runs) {
  if (!Array.isArray(runs)) return { text: '', media: '', mediaKind: '', emotes: [] };
  let text = '', plain = '', media = '', mediaKind = '';
  const emotes = [], seenCode = new Set();
  for (const r of runs) {
    if (!r) continue;
    if (typeof r.text === 'string') {
      text += r.text;
      plain += r.text;
    } else if (r.emoji) {
      if (r.emoji.isCustomEmoji) {
        const thumbs = r.emoji.image?.thumbnails;
        const url = Array.isArray(thumbs) && thumbs.length ? thumbs[thumbs.length - 1]?.url : '';
        if (typeof url === 'string' && /^https:\/\//i.test(url) && emotes.length < 12) {
          const code = ':yt' + emotes.length + ':';
          if (!seenCode.has(code)) {
            seenCode.add(code);
            emotes.push({ code, url });
          }
          text += ' ' + code + ' ';
        }
      } else {
        const sym = r.emoji.emojiId || r.emoji.shortcuts?.[0] || '';
        text += sym;
        plain += sym;
      }
    }
  }
  const clean = text.replace(/\s+/g, ' ').trim();
  if (!plain.trim() && emotes.length === 1) {
    return { text: '', media: emotes[0].url, mediaKind: /\.gif(?:[?#]|$)/i.test(emotes[0].url) ? 'gif' : 'image', emotes: [] };
  }
  return { text: clean, media, mediaKind, emotes };
}

function pickThumb(photo) {
  const arr = photo?.thumbnails;
  if (!Array.isArray(arr) || !arr.length) return '';
  const best = arr[arr.length - 1]?.url || arr[0]?.url || '';
  return typeof best === 'string' && /^https:\/\//i.test(best) ? best : '';
}

function hasModBadge(badges) {
  if (!Array.isArray(badges)) return false;
  return badges.some(b => {
    const t = b?.liveChatAuthorBadgeRenderer?.icon?.iconType || '';
    return t === 'MODERATOR' || t === 'OWNER';
  });
}

function textOf(obj) {
  if (!obj) return '';
  if (typeof obj.simpleText === 'string') return obj.simpleText;
  if (Array.isArray(obj.runs)) return obj.runs.map(r => r?.text || '').join('');
  return '';
}

function reqSignal(signal, ms = 20000) {
  return typeof AbortSignal.any === 'function'
    ? AbortSignal.any([signal, AbortSignal.timeout(ms)])
    : signal;
}

async function resolveLiveVideo(target, signal) {
  if (target.startsWith('v:')) return target.slice(2);
  const pageUrl = target.startsWith('UC')
    ? 'https://www.youtube.com/channel/' + encodeURIComponent(target) + '/live'
    : 'https://www.youtube.com/' + encodeURIComponent(target) + '/live';
  const res = await fetch(pageUrl, { headers: BASE_HEADERS, signal: reqSignal(signal) });
  if (res.ok) {
    const html = await res.text();
    if (html.includes('"isLive":true') || html.includes('"liveChatRenderer"')) {
      const canon = html.match(/<link rel="canonical" href="[^"]*v=([a-zA-Z0-9_-]{11})"/);
      if (canon) return canon[1];
      const vid = html.match(/"videoId":"([a-zA-Z0-9_-]{11})"/);
      if (vid) return vid[1];
    }
  }
  if (target.startsWith('@') && /^[a-zA-Z0-9_-]{11}$/.test(target.slice(1))) {
    return target.slice(1);
  }
  return '';
}

function parseAction(action, target) {
  const item = action?.addChatItemAction?.item;
  if (!item || typeof item !== 'object') return null;

  if (item.liveChatTextMessageRenderer) {
    const m = item.liveChatTextMessageRenderer;
    const { text, media, mediaKind, emotes } = extractRuns(m.message?.runs);
    if (!text && !media && !emotes.length) return null;
    return {
      platform: 'youtube', kind: 'chat',
      id: m.id ? 'yt-' + m.id : '',
      user: textOf(m.authorName) || 'İzleyici',
      avatar: pickThumb(m.authorPhoto),
      mod: hasModBadge(m.authorBadges),
      level: 0, text, media, mediaKind, emotes
    };
  }

  if (item.liveChatPaidMessageRenderer) {
    const m = item.liveChatPaidMessageRenderer;
    const amount = textOf(m.purchaseAmountText);
    const { text, media, mediaKind, emotes } = extractRuns(m.message?.runs);
    return {
      platform: 'youtube', kind: 'gift',
      id: m.id ? 'yt-' + m.id : '',
      user: textOf(m.authorName) || 'İzleyici',
      avatar: pickThumb(m.authorPhoto),
      mod: hasModBadge(m.authorBadges),
      level: 0,
      text: '🎁 ' + (amount || 'Super Chat') + (text ? ' — ' + text : ''),
      media, mediaKind, emotes
    };
  }

  if (item.liveChatPaidStickerRenderer) {
    const m = item.liveChatPaidStickerRenderer;
    const amount = textOf(m.purchaseAmountText);
    const sticker = pickThumb(m.sticker);
    return {
      platform: 'youtube', kind: 'gift',
      id: m.id ? 'yt-' + m.id : '',
      user: textOf(m.authorName) || 'İzleyici',
      avatar: pickThumb(m.authorPhoto),
      mod: hasModBadge(m.authorBadges),
      level: 0,
      text: '🎁 ' + (amount || 'Super Sticker'),
      media: sticker,
      mediaKind: sticker ? 'gif' : ''
    };
  }

  if (item.liveChatMembershipItemRenderer) {
    const m = item.liveChatMembershipItemRenderer;
    const label = textOf(m.headerSubtext) || textOf(m.headerPrimaryText) || 'Kanala katıldı';
    const { text } = extractRuns(m.message?.runs);
    return {
      platform: 'youtube', kind: 'gift',
      id: m.id ? 'yt-' + m.id : '',
      user: textOf(m.authorName) || 'Üye',
      avatar: pickThumb(m.authorPhoto),
      mod: hasModBadge(m.authorBadges),
      level: 0,
      text: '🎁 ' + label + (text ? ' — ' + text : '')
    };
  }

  if (item.liveChatSponsorshipsGiftPurchaseAnnouncementRenderer) {
    const m = item.liveChatSponsorshipsGiftPurchaseAnnouncementRenderer;
    const hdr = m.header?.liveChatSponsorshipsHeaderRenderer;
    if (!hdr) return null;
    return {
      platform: 'youtube', kind: 'gift',
      id: m.id ? 'yt-' + m.id : '',
      user: textOf(hdr.authorName) || 'Destekçi',
      avatar: pickThumb(hdr.authorPhoto),
      mod: hasModBadge(hdr.authorBadges),
      level: 0,
      text: '🎁 ' + (textOf(hdr.primaryText) || 'Üyelik hediye etti')
    };
  }

  return null;
}

function init(push, report, remove) {
  const rooms = new Map();

  function schedule(target, room, delay) {
    if (rooms.get(target) !== room || room.stopped) return;
    clearTimeout(room.timer);
    room.timer = setTimeout(() => { room.timer = null; connect(target, room); }, delay);
  }

  async function connect(target, room) {
    if (rooms.get(target) !== room || room.stopped) return;
    report(target, 'waiting');
    const ctrl = new AbortController();
    room.ctrl = ctrl;

    const retry = () => {
      if (rooms.get(target) !== room || room.stopped) return;
      report(target, 'offline');
      const delay = room.backoff;
      room.backoff = Math.min(45000, room.backoff * 2);
      schedule(target, room, delay);
    };

    try {
      const videoId = await resolveLiveVideo(target, ctrl.signal);
      if (room.stopped || rooms.get(target) !== room) return;
      if (!videoId) return retry();

      const chatRes = await fetch('https://www.youtube.com/live_chat?is_popout=1&v=' + encodeURIComponent(videoId), {
        headers: BASE_HEADERS,
        signal: reqSignal(ctrl.signal)
      });
      if (!chatRes.ok) return retry();
      const html = await chatRes.text();
      const apiKey = (html.match(/"INNERTUBE_API_KEY":"([^"]+)"/) || [])[1];
      const clientVer = (html.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/) || [])[1] || '2.20260101.00.00';
      const dataMatch = html.match(/window\["ytInitialData"\]\s*=\s*(\{.+?\});\s*<\/script>/s);
      if (!apiKey || !dataMatch) return retry();

      const initData = JSON.parse(dataMatch[1]);
      const lcr = initData?.contents?.liveChatRenderer;
      if (!lcr) return retry();

      const modes = lcr.header?.liveChatHeaderRenderer?.viewSelector?.sortFilterSubMenuRenderer?.subMenuItems || [];
      const reloadCont = modes[1]?.continuation?.reloadContinuationData?.continuation || '';
      let continuation = reloadCont
        || lcr.continuations?.[0]?.invalidationContinuationData?.continuation
        || lcr.continuations?.[0]?.timedContinuationData?.continuation;
      if (!continuation) return retry();

      // Record initial backlog IDs so we only emit fresh live messages after connecting
      const seenInit = new Set();
      for (const a of (lcr.actions || [])) {
        const parsed = parseAction(a, target);
        if (parsed && parsed.id) seenInit.add(parsed.id);
      }

      room.backoff = 15000;
      report(target, 'live');
      let skipFirstPoll = Boolean(reloadCont);

      while (!room.stopped && rooms.get(target) === room && continuation) {
        const pr = await fetch('https://www.youtube.com/youtubei/v1/live_chat/get_live_chat?key=' + encodeURIComponent(apiKey), {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json',
            'User-Agent': UA,
            'Origin': 'https://www.youtube.com',
            'Referer': 'https://www.youtube.com/live_chat?is_popout=1&v=' + videoId
          },
          body: JSON.stringify({
            context: { client: { clientName: 'WEB', clientVersion: clientVer, hl: 'tr', gl: 'TR' } },
            continuation
          }),
          signal: reqSignal(ctrl.signal)
        });
        if (!pr.ok) return retry();
        const pj = await pr.json();
        const lcc = pj?.continuationContents?.liveChatContinuation;
        if (!lcc) return retry();

        const actions = lcc.actions || [];
        if (skipFirstPoll) {
          for (const a of actions) {
            const parsed = parseAction(a, target);
            if (parsed && parsed.id) seenInit.add(parsed.id);
          }
          skipFirstPoll = false;
        } else {
          for (const a of actions) {
            const parsed = parseAction(a, target);
            const deleted=a?.markChatItemAsDeletedAction?.targetItemId||a?.removeChatItemAction?.targetItemId;
            if(deleted)remove?.('yt-'+deleted);
            if (parsed && (!parsed.id || !seenInit.has(parsed.id))) push({...parsed,channel:target});
          }
        }

        const cObj = (lcc.continuations || [])[0];
        const cData = cObj?.invalidationContinuationData || cObj?.timedContinuationData;
        continuation = cData?.continuation || '';
        if (!continuation) return retry();

        const waitMs = Math.max(1200, Math.min(5000, Number(cData?.timeoutMs) || 2500));
        await new Promise((resolve) => {
          const t = setTimeout(resolve, waitMs);
          ctrl.signal.addEventListener('abort', () => { clearTimeout(t); resolve(); }, { once: true });
        });
      }
      if (!room.stopped && rooms.get(target) === room) retry();
    } catch {
      if (!room.stopped && rooms.get(target) === room) retry();
    }
  }

  return {
    sync(accounts) {
      for (const [target, room] of rooms) {
        if (!accounts.includes(target)) {
          room.stopped = true;
          clearTimeout(room.timer);
          try { room.ctrl?.abort(); } catch {}
          rooms.delete(target);
        }
      }
      for (const target of accounts) {
        if (!rooms.has(target)) {
          const room = { timer: null, ctrl: null, backoff: 15000, stopped: false };
          rooms.set(target, room);
          connect(target, room);
        }
      }
    }
  };
}

module.exports = { init, normalizeTarget, parseAction };
