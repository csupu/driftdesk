// The four quality modes. A mode decides which widget types run (`off` leaves some out, `only` keeps just these), how often
// effects draw, and how sharp the moving wallpaper is. The layout in config.widgets is never changed by a mode.
const EFFECTS = ['particles', 'visualizer', 'ornament'];
export const modes = {
  Full: { about: 'Everything', fps: 30, sharp: 1 },
  Balanced: { about: 'No falling particles or mini browser, and calmer motion', fps: 20, sharp: .75, off: ['particles', 'browser'] },
  Light: { about: 'The main screen without effects or the heavy side panels', fps: 15, sharp: .5, off: [...EFFECTS, 'browser', 'perf', 'games', 'agents', 'command', 'mixer', 'sound', 'brightness', 'updates', 'rainmeter'] },
  // fps 0 is a still picture. For visual effects here instead of the system dials, swap 'stats' for ...EFFECTS and set fps to 15.
  Minimal: { about: 'Wallpaper, music, date, time, weather and system dials', fps: 0, sharp: 1, only: ['player', 'date', 'clock', 'weather', 'stats'] },
};
export const modeOf = name => modes[name] ?? modes.Full;
export const runs = (name, type) => { const m = modeOf(name); return m.only ? m.only.includes(type) : !m.off?.includes(type); };
