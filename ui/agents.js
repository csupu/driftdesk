// One agent panel: a list, the chat you pick, a reply box and a way to start a new agent.
// Used by the Agent panel widget (one per app) and by the tabs of the raised Agents panel.
import { call, on, el, toast, ago } from './core.js';
/** Which Orca agents belong to a panel. freecode is its own app and is read from its own chats. */
export const SOURCES = { Claude: a => a.agent === 'claude', Codex: a => a.agent === 'codex', OpenCode: a => /^opencode/.test(a.agent), freecode: null };
const LAUNCH = { Claude: 'claude', Codex: 'codex', OpenCode: 'opencode' };
const order = { blocked: 0, waiting: 0, working: 1 };

/** Builds the panel in root and returns a function that stops it. */
export function agentPanel(root, { source = 'All', wide = false } = {}) {
  const free = source === 'freecode', mine = SOURCES[source] ?? (() => true);
  const count = el('small'), list = el('div.agents'), view = el('div.thread'), box = el('div.split' + (wide ? '' : '.stack'), {}, list, view); let sel = null, all = [], shownAt;
  const openApp = () => (free ? call('apps.launch', { id: 'freecode' }) : call('orca.show')).catch(e => toast(e.message));
  const close = () => { sel = null; box.classList.remove('open'); view.replaceChildren(el('p.empty', {}, 'Pick a chat to read it.')); draw(); };
  const back = () => !wide && el('button', { onclick: close }, '‹ All chats');
  const start = async () => {
    if (free) return openApp();
    sel = null; box.classList.add('open'); view.replaceChildren(back(), el('p.empty', {}, 'Reading workspaces…'));
    let t; try { t = await call('orca.targets'); } catch (e) { return view.replaceChildren(back(), el('p.empty', {}, e.message)); }
    const ag = el('select', { 'aria-label': 'Agent' }, t.agents.map(a => el('option', { value: a.id, selected: LAUNCH[source] ? a.id === LAUNCH[source] : a.isDefault }, a.name)));
    const ws = el('select', { 'aria-label': 'Workspace' }, t.worktrees.map(w => el('option', { value: w.id }, `${w.repo ?? w.kind} / ${w.name}`)));
    const text = el('textarea', { placeholder: 'What should it do?', rows: 6 });
    const go = el('button.main', { onclick: async () => { if (!text.value.trim()) return text.focus(); go.disabled = true; try { await call('orca.launch', { agent: ag.value, worktree: ws.value, prompt: text.value.trim() }); toast('Agent started'); close(); } catch (e) { toast(e.message); go.disabled = false; } } }, 'Start agent');
    view.replaceChildren(...[back(), el('h3', {}, `New ${LAUNCH[source] ? source : ''} agent`), !LAUNCH[source] && ag, ws, text, go].filter(Boolean)); text.focus();
  };
  const fill = async (a, log) => {
    try { const r = await call(free ? 'freecode.read' : 'orca.read', { id: a.id }); if (sel !== a.id) return; const end = log.scrollTop + log.clientHeight > log.scrollHeight - 60 || !shownAt; shownAt = a.updated;
      const ms = messages(r); log.replaceChildren(...(ms.length ? ms.map(m => el('div.msg.' + m.role, {}, m.text)) : [el('p.empty', {}, 'Nothing written yet.')])); if (end) log.scrollTop = 1e9; }
    catch (e) { log.replaceChildren(el('p.empty', {}, e.message)); }
  };
  let refresh = () => {};
  const show = a => {
    sel = a.id; shownAt = null; box.classList.add('open'); draw();
    const chat = a.kind === 'chat', log = el('div.log', {}, el('p.empty', {}, 'Loading…')), text = el('textarea', { rows: 3, placeholder: chat ? 'Message this agent' : 'Terminal agents take messages in Orca', disabled: !chat });
    const send = async now => { const t = text.value.trim(); if (!t) return; text.disabled = true; try { await call('orca.send', { id: a.id, text: t, now }); text.value = ''; log.append(el('div.msg.user', {}, t)); log.scrollTop = 1e9; toast(now ? 'Sent into the current turn' : 'Sent'); } catch (e) { toast(e.message); } text.disabled = false; };
    text.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); send(false); } };
    view.replaceChildren(...[back(), el('h3', {}, a.title ?? a.workspace), el('p.sub', {}, `${a.agent} · ${[a.repo, a.workspace].filter(Boolean).join(' / ')} · ${a.state}`), log,
      free ? el('button.main', { onclick: openApp }, 'Reply in freecode') : el('div.compose', {}, text, el('button.main', { onclick: () => send(false), disabled: !chat }, 'Send'), a.state === 'working' && chat && el('button', { onclick: () => send(true), title: 'Interrupts the turn it is on' }, 'Send now'))].filter(Boolean));
    if (!a.id) return log.replaceChildren(el('p.empty', {}, 'This agent has not reported to Orca yet. Open Orca to see it.'));
    refresh = () => { const n = all.find(x => x.id === a.id); if (sel === a.id && n && n.updated !== shownAt) fill(n, log); };
    fill(a, log);
  };
  function draw() {
    const w = all.filter(a => a.state === 'working').length, n = all.filter(a => a.state in { blocked: 1, waiting: 1 }).length; count.textContent = `${w} working${n ? `, ${n} need you` : ''}`;
    list.replaceChildren(...(all.length ? all.map(a => el('button.agent.' + a.state + (a.id === sel && sel ? '.on' : ''), { onclick: () => show(a) }, el('b', {}, a.title ?? a.workspace ?? 'Agent'),
      el('small', {}, `${source === 'All' ? a.agent + ' · ' : ''}${a.workspace ?? ''} · ${a.state === 'blocked' || a.state === 'waiting' ? 'needs you' : a.state} · ${ago(+a.updated)}`), !wide && a.last && el('p', {}, a.last))) : [el('p.empty', {}, free ? 'No freecode chats yet.' : `No ${source === 'All' ? '' : source + ' '}agents in Orca yet.`)]));
  }
  const take = rows => { all = rows.sort((a, b) => (order[a.state] ?? 3) - (order[b.state] ?? 3) || b.updated - a.updated); draw(); refresh(); };
  root.append(el('div.top', {}, el('b', {}, source === 'All' ? 'Every agent' : source), count, el('button', { onclick: start }, 'New'), !wide && el('button', { onclick: openApp }, free ? 'Open app' : 'Orca')), box);
  view.append(el('p.empty', {}, 'Pick a chat to read it.'));
  if (!free) return on('orca', o => o.error ? list.replaceChildren(el('p.empty', {}, o.error)) : take(o.agents.filter(mine)));
  const read = () => document.body.classList.contains('paused') || call('freecode.list').then(take, e => list.replaceChildren(el('p.empty', {}, e.message)));
  read(); const t = setInterval(read, 12000); return () => clearInterval(t);
}

/** Orca's transcript as [{role, text}]. Entries vary by agent, so take any that carry text. */
export function messages(r) {
  const rows = r.entries ?? r.messages ?? r.items ?? Object.values(r).find(Array.isArray) ?? [];
  const text = v => typeof v === 'string' ? v : Array.isArray(v) ? v.map(text).filter(Boolean).join('\n') : v?.text ? text(v.text) : v?.content ? text(v.content) : '';
  return rows.map(e => ({ role: /user|person|human/i.test(e.role ?? e.type ?? e.from ?? '') ? 'user' : 'bot', text: text(e.text ?? e.content ?? e.message ?? '').trim() })).filter(m => m.text);
}
