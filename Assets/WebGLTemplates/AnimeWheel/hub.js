// The Web player supplies the same geometry and palette as the Unity wheel.
// Only browser-local GIFs are used. The result and the audit never depend on this view.
(() => {
  'use strict';
  const canvas = document.getElementById('unity-canvas');
  const hub = document.createElement('button');
  hub.id = 'wheel-hub';
  hub.hidden = true;
  hub.setAttribute('aria-label', 'Изменить центр колеса');
  hub.innerHTML = `<span class="hub-clip" hidden><img alt=""></span>
    <span class="hub-pencil"><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
      <path d="M4 16L16 4q2-2 4 0t0 4L8 20l-5 1zM14 6l4 4"/></svg></span>`;
  const dialog = document.createElement('dialog');
  dialog.id = 'hub-dialog';
  dialog.setAttribute('aria-labelledby', 'hub-title');
  dialog.innerHTML = `
    <header><h2 id="hub-title">Центр колеса</h2><button class="dismiss" aria-label="Закрыть">×</button></header>
    <nav><button class="counter">Счётчик участников</button><button class="gif">GIF</button></nav>
    <section>
      <div class="library">
        <h3>Мои GIF</h3>
        <input type="file" accept="image/gif,.gif" multiple hidden>
        <button class="upload"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
          <path d="M4 15v5h16v-5M12 16V3M6 9l6-6 6 6"/></svg>Загрузить GIF</button>
        <div class="gallery"></div>
        <p>Файлы хранятся только в этом браузере.</p>
      </div>
      <div class="preview">
        <h3>Предпросмотр</h3>
        <div class="mini-wheel"><div class="hub-clip">
          <img alt="" hidden><strong></strong>
        </div></div>
        <label>Масштаб <input type="range" min="50" max="200" value="100"><output>100%</output></label>
      </div>
    </section>
    <footer><span role="alert"></span><button class="cancel">Отмена</button><button class="apply">Применить</button></footer>`;
  document.body.append(hub, dialog);
  const el = selector => dialog.querySelector(selector);
  const fileInput = el('[type=file]'), range = el('[type=range]');
  const gallery = el('.gallery'), alert = el('[role=alert]');
  const library = new Map();
  let active = '', draft = '', scale = 100, gifMode = false, busy = false;
  let placement, database, loaded;

  function position() {
    if (!placement) return;
    const {x,y,diameter,bottom} = placement;
    const rect = canvas.getBoundingClientRect();
    const host = document.fullscreenElement || document.body;
    if (hub.parentElement !== host) host.append(hub);
    const size = rect.width * diameter;
    const cut = size / 2 - (bottom - y) * rect.height;
    Object.assign(hub.style, {
      left: rect.left + rect.width * x + 'px', top: rect.top + rect.height * y + 'px',
      width: size + 'px', height: size + 'px',
      clipPath: cut > 0 ? 'inset(-20% -20% ' + cut + 'px -20%)' : 'none'
    });
    hub.hidden = false;
  }
  window.addEventListener('resize', position);
  document.addEventListener('fullscreenchange', position);
  window.AnimeWheelHub = {
    place(x,y,diameter,bottom,count,colors) {
      placement = {x,y,diameter,bottom,count};
      const roles = ['bg','surface','panel','raised','border','text','muted','accent','ink','gold','error','first','orange','pink','second'];
      const values = colors.split(',');
      for (const target of [hub,dialog])
        roles.forEach((role,i) => target.style.setProperty('--hub-' + role, values[i]));
      position();
      loaded ||= load();
    },
    hide() {
      placement = null;
      hub.hidden = true;
    }
  };

  function transaction(operation) {
    return new Promise((resolve,reject) => {
      const tx = database.transaction('images','readwrite');
      const result = operation(tx.objectStore('images'));
      tx.oncomplete = () => resolve(result.result);
      tx.onabort = () => reject(tx.error);
    });
  }
  function remember(row) {
    library.set(row.id, {name:row.name, url:URL.createObjectURL(row.file)});
  }
  async function load() {
    try {
      database = await new Promise((resolve,reject) => {
        const req = indexedDB.open('AnimeWheel.Hub',1);
        req.onupgradeneeded = () => req.result.createObjectStore('images',{keyPath:'id'});
        req.onsuccess = () => resolve(req.result);
        req.onerror = () => reject(req.error);
      });
      const rows = await transaction(store => store.getAll());
      for (const row of rows) {
        if (row.id === 'settings') {
          active = row.selected;
          scale = row.scale;
        } else remember(row);
      }
      if (!library.has(active)) active = '';
      renderHub();
    } catch {
      database = null;
      el('.library p').textContent = 'Хранилище недоступно. GIF останутся до перезагрузки страницы.';
    }
  }
  function renderHub() {
    const img = hub.querySelector('img');
    img.parentNode.hidden = !active;
    if (active) {
      img.src = library.get(active).url;
      img.style.transform = 'scale(' + scale/100 + ')';
    } else img.removeAttribute('src');
  }
  function preview() {
    const img = el('.mini-wheel img');
    const show = gifMode && library.has(draft);
    el('.counter').setAttribute('aria-pressed', !gifMode);
    el('.gif').setAttribute('aria-pressed', gifMode);
    el('.library').hidden = !gifMode;
    el('label').hidden = !gifMode;
    el('strong').hidden = show;
    el('strong').textContent = placement?.count || 0;
    img.hidden = !show;
    if (show) {
      const url = library.get(draft).url;
      if (img.src !== url) img.src = url;
      img.style.transform = 'scale(' + range.value/100 + ')';
    } else img.removeAttribute('src');
    range.disabled = !show;
    el('output').textContent = range.value + '%';
    el('.apply').disabled = busy || (gifMode && !show);
    el('.upload').disabled = busy;
    for (const item of gallery.children) {
      item.firstChild.setAttribute('aria-pressed', item.dataset.id === draft);
      item.lastChild.disabled = busy || item.dataset.id === active;
      item.lastChild.title = item.dataset.id === active ? 'Сначала смените центр колеса' : 'Удалить GIF';
    }
  }
  function thumbnails() {
    gallery.replaceChildren();
    for (const [id,entry] of library) {
      const tile = document.createElement('div');
      tile.dataset.id = id;
      const button = document.createElement('button');
      button.title = entry.name;
      const img = document.createElement('img');
      img.alt = entry.name;
      img.loading = 'lazy';
      img.src = entry.url;
      button.append(img);
      button.onclick = () => { draft = id; preview(); };
      const remove = document.createElement('button');
      remove.className = 'remove';
      remove.textContent = '×';
      remove.setAttribute('aria-label','Удалить ' + entry.name);
      remove.onclick = async () => {
        if (busy || active === id) return;
        busy = true;
        preview();
        try {
          if (database) await transaction(store => store.delete(id));
          URL.revokeObjectURL(entry.url);
          library.delete(id);
          if (draft === id) draft = library.keys().next().value || '';
          tile.remove();
        } catch { alert.textContent = 'Не удалось удалить GIF.'; }
        finally { busy = false; preview(); }
      };
      tile.append(button,remove);
      gallery.append(tile);
    }
    preview();
  }
  async function validate(file) {
    const signature = await file.slice(0,6).text();
    if (signature !== 'GIF87a' && signature !== 'GIF89a') throw Error();
    const img = new Image();
    img.src = URL.createObjectURL(file);
    try { await img.decode(); } finally { URL.revokeObjectURL(img.src); }
  }
  el('.upload').onclick = () => fileInput.click();
  fileInput.onchange = async () => {
    const files = Array.from(fileInput.files);
    fileInput.value = '';
    busy = true;
    preview();
    alert.textContent = '';
    for (const file of files) {
      try { await validate(file); }
      catch { alert.textContent = 'Выберите исправный GIF.'; continue; }
      try {
        const row = {id:crypto.randomUUID(), file, name:file.name};
        if (database) await transaction(store => store.put(row));
        remember(row);
        draft = row.id;
      } catch { alert.textContent = 'Не удалось сохранить GIF. Проверьте свободное место.'; }
    }
    busy = false;
    if (!dialog.open) return;
    thumbnails();
    gallery.scrollTop = gallery.scrollHeight;
  };
  hub.onclick = async () => {
    await loaded;
    if (!placement || dialog.open) return;
    draft = active || library.keys().next().value || '';
    gifMode = !!active;
    range.value = scale;
    alert.textContent = '';
    thumbnails();
    dialog.showModal();
  };
  el('.counter').onclick = () => { gifMode = false; preview(); };
  el('.gif').onclick = () => { gifMode = true; preview(); };
  el('.dismiss').onclick = el('.cancel').onclick = () => dialog.close();
  el('.apply').onclick = async () => {
    const settings = {id:'settings', selected:gifMode ? draft : '', scale:Number(range.value)};
    busy = true;
    preview();
    try {
      if (database) await transaction(store => store.put(settings));
      active = settings.selected;
      scale = settings.scale;
      renderHub();
      dialog.close();
    } catch { alert.textContent = 'Не удалось сохранить настройки.'; }
    finally { busy = false; preview(); }
  };
  range.oninput = preview;
  dialog.onclose = () => {
    gallery.replaceChildren();
    el('.mini-wheel img').removeAttribute('src');
    canvas.focus({preventScroll:true});
  };
  // Do not pass an editor shortcut or a touch on the dialog to the player.
  for (const type of ['keydown','keyup','pointerdown','pointerup','mousedown','mouseup','touchstart','touchend','wheel']) {
    dialog.addEventListener(type, event => event.stopPropagation());
  }
})();
