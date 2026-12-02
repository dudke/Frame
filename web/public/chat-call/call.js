const api = '/api/personal/chat/calls';
const ticket = location.hash.slice(1);
history.replaceState(null, '', location.pathname);
const byId = id => document.getElementById(id);
const status = byId('status');
const accept = byId('accept'), end = byId('end'), mute = byId('mute'), play = byId('play');
const remoteAudio = byId('remote-audio'), remoteVideo = byId('remote-video');
let credential, iceServers, peer, localStream, media, timer, session, stopped = false, remoteSet = false;
let callerReady = false;

async function request(path, data) {
  const headers = data ? { 'Content-Type': 'application/json' } : {};
  if (credential) headers['X-Frame-Call'] = credential;
  const abort = new AbortController();
  const timeout = setTimeout(() => abort.abort(), 8000);
  try {
    const response = await fetch(api + path, {
      method: data ? 'POST' : 'GET', body: data ? JSON.stringify(data) : undefined, headers,
      cache: 'no-store', credentials: 'omit', signal: abort.signal
    });
    const result = await response.json();
    if (!response.ok) throw new Error(result.message || '通话连接失败');
    return result.data;
  } catch (error) {
    if (abort.signal.aborted) throw new Error('通话服务连接超时');
    throw error;
  } finally { clearTimeout(timeout); }
}

function tellServer() {
  if (!credential) return;
  fetch(api + '/state', {
    method: 'POST', credentials: 'omit', keepalive: true,
    headers: { 'X-Frame-Call': credential, 'Content-Type': 'application/json' },
    body: JSON.stringify({ action: 'end' })
  }).catch(() => {});
}

function close(message, send = true) {
  if (stopped) return;
  stopped = true;
  clearTimeout(timer);
  if (send) tellServer();
  if (peer) peer.close();
  if (localStream) localStream.getTracks().forEach(track => track.stop());
  for (const element of [remoteAudio, remoteVideo, byId('local-video')]) element.srcObject = null;
  byId('video-stage').hidden = true;
  for (const button of [accept, end, mute, play]) button.hidden = true;
  status.textContent = message;
}

async function capture() {
  localStream = await navigator.mediaDevices.getUserMedia({ audio: true, video: session.kind === 'video' });
  if (stopped) {
    localStream.getTracks().forEach(track => track.stop());
    return false;
  }
  if (session.kind === 'video') {
    byId('video-stage').hidden = false;
    byId('local-video').srcObject = localStream;
  }
  mute.hidden = false;
  return true;
}

function connection() {
  if (peer) return peer;
  peer = new RTCPeerConnection({ iceServers });
  localStream.getTracks().forEach(track => peer.addTrack(track, localStream));
  const remoteStream = new MediaStream();
  media = session.kind === 'video' ? remoteVideo : remoteAudio;
  media.srcObject = remoteStream;
  peer.ontrack = ({ track }) => {
    remoteStream.addTrack(track);
    media.play().catch(() => { if (!stopped) play.hidden = false; });
  };
  peer.onconnectionstatechange = () => {
    if (stopped) return;
    if (peer.connectionState === 'connected') status.textContent = '通话中';
    if (peer.connectionState === 'disconnected') status.textContent = '网络连接中断，正在恢复…';
    if (peer.connectionState === 'failed') close('媒体连接失败，请检查网络或中继配置后重试。');
  };
  return peer;
}

async function localDescription(conn, description) {
  await conn.setLocalDescription(description);
  if (conn.iceGatheringState !== 'complete') {
    await new Promise((resolve, reject) => {
      const ready = () => { if (conn.iceGatheringState === 'complete') finish(); };
      const timeout = setTimeout(() => finish(new Error('网络连接准备超时')), 10000);
      function finish(error) {
        conn.removeEventListener('icegatheringstatechange', ready);
        clearTimeout(timeout);
        if (error) reject(error);
        else resolve();
      }
      conn.addEventListener('icegatheringstatechange', ready);
      ready();
    });
  }
  return conn.localDescription.sdp;
}

async function poll() {
  try {
    const result = await request('/state');
    if (stopped) return;
    session = result;
    if (result.state === 'ended') return close('通话已结束', false);
    if (result.state === 'accepted' && localStream) {
      if (!peer) status.textContent = '正在连接…';
      if (result.caller && callerReady && !peer) {
        const conn = connection();
        const sdp = await localDescription(conn, await conn.createOffer());
        if (!stopped) await request('/state', { action: 'offer', sdp });
      } else if (!result.caller && result.offer && !peer) {
        const conn = connection();
        await conn.setRemoteDescription({ type: 'offer', sdp: result.offer });
        const sdp = await localDescription(conn, await conn.createAnswer());
        if (!stopped) await request('/state', { action: 'answer', sdp });
      } else if (peer && result.caller && result.answer && !remoteSet) {
        await peer.setRemoteDescription({ type: 'answer', sdp: result.answer });
        remoteSet = true;
      }
    }
    if (!stopped) timer = setTimeout(poll, peer?.connectionState === 'connected' ? 4000 : 1500);
  } catch (error) { if (!stopped) close(error.message || '通话连接中断'); }
}

accept.onclick = async () => {
  accept.disabled = true;
  status.textContent = '正在请求设备权限…';
  try {
    if (!await capture()) return;
    if (session.caller) {
      callerReady = true;
      status.textContent = session.state === 'ringing' ? '正在等待对方接听…' : '正在连接…';
    } else {
      await request('/state', { action: 'accept' });
      if (!stopped) status.textContent = '正在连接…';
    }
    accept.hidden = true;
  } catch (error) {
    const denied = ['NotAllowedError', 'NotFoundError', 'NotReadableError'].includes(error.name);
    close(denied ? '无法使用麦克风或摄像头，请检查权限或在系统浏览器中打开通话。' : error.message);
  }
};
mute.onclick = () => {
  const track = localStream?.getAudioTracks()[0];
  if (!track) return;
  track.enabled = !track.enabled;
  mute.textContent = track.enabled ? '静音' : '取消静音';
  mute.setAttribute('aria-pressed', String(!track.enabled));
};
play.onclick = () => media?.play().then(() => { play.hidden = true; }).catch(() => {});
end.onclick = () => close('通话已结束');
window.addEventListener('pagehide', () => close('通话已结束'));

try {
  if (!/^[0-9a-f]{64}$/i.test(ticket)) throw new Error('邀请已失效，请从聊天重新打开。');
  ({ credential, iceServers } = await request('/redeem', { ticket }));
  if (!navigator.mediaDevices?.getUserMedia || typeof RTCPeerConnection !== 'function')
    throw new Error('当前网页环境不支持通话，请在支持 WebRTC 的浏览器中使用。');
  session = await request('/state');
  if (session.state === 'ended') throw new Error('通话已结束');
  byId('title').textContent = session.kind === 'video' ? '视频通话' : '语音通话';
  status.textContent = session.caller ? '点击开启设备，等待对方接听。' : '好友邀请你通话。';
  accept.textContent = session.caller ? '开启设备' : '接听';
  end.textContent = session.caller ? '挂断' : '拒绝 / 挂断';
  mute.textContent = '静音';
  accept.hidden = end.hidden = false;
  timer = setTimeout(poll, 1500);
} catch (error) { close(error.message || '通话暂不可用'); }
