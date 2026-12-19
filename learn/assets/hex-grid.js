/*
 * HexGrid: shows an output report as a coloured byte grid.
 * Depends on report-map.js (window.DS).
 *
 *   HexGrid.show(el, bytes)                 read-only, annotated; hover or focus a cell to decode it
 *   HexGrid.exercise(el, { target, hints }) editable; Check marks each wrong byte
 *       target: { index: value, ... }  every other byte must be 0x00
 *       hints:  { index: 'hint text' } optional, shown for a wrong byte
 */
(function () {
  const DS = window.DS;

  function describe(i, value) {
    const f = DS.fieldAt(i);
    if (!f) return `byte ${i}`;
    const range = f.first === f.last ? `byte ${i}` : `byte ${i} (part of ${f.first}-${f.last})`;
    let html = `<strong>${range}</strong> · <span class="sw g-${f.group}"></span>${DS.groups[f.group]} · <code>${f.name}</code>`;
    html += ` = <code>0x${DS.hex(value)}</code>`;
    if (f.note) html += `<br>${f.note}`;
    const flags = DS.flagBits[i];
    if (flags) {
      const on = flags.bits.map((name, b) => (value >> b) & 1 ? `bit ${b} (0x${DS.hex(1 << b)}) ${name || 'unnamed'}` : null).filter(Boolean);
      html += `<br><span class="bits">0b${value.toString(2).padStart(8, '0')}: ${on.length ? on.join(', ') : 'no fields applied'}</span>`;
    }
    if (i === 11 || i === 22) {
      const m = DS.triggerModes.find(t => t.mode === value);
      html += `<br>Mode: ${m ? `${m.name}${m.official ? '' : ' (unofficial)'}` : (value === 0 ? 'none of the documented modes' : 'not in this course\'s table')}`;
    }
    return html;
  }

  function legend() {
    const used = [...new Set(DS.fields.map(f => f.group))];
    return `<div class="legend">${used.map(g => `<span><span class="sw g-${g}"></span>${DS.groups[g]}</span>`).join('')}</div>`;
  }

  function build(el, len, editable) {
    el.classList.add('hexgrid');
    el.innerHTML = `<div class="grid" role="group" aria-label="output report bytes"></div>${legend()}<div class="info" aria-live="polite">Hover or focus a byte to decode it.</div>`;
    const grid = el.querySelector('.grid');
    const info = el.querySelector('.info');
    const cells = [];
    for (let i = 0; i < len; i++) {
      const f = DS.fieldAt(i);
      const cell = document.createElement('div');
      cell.className = `cell g-${f ? f.group : 'reserved'}`;
      cell.innerHTML = `<span class="idx">${i}</span>` + (editable
        ? `<input maxlength="2" value="00" aria-label="byte ${i}" spellcheck="false">`
        : `<span class="val" tabindex="0"></span>`);
      grid.appendChild(cell);
      cells.push(cell);
    }
    const valueOf = i => editable ? (parseInt(cells[i].querySelector('input').value, 16) || 0) : cells[i]._v;
    const showInfo = i => {
      cells.forEach(c => c.classList.remove('active'));
      cells[i].classList.add('active');
      info.innerHTML = describe(i, valueOf(i));
    };
    cells.forEach((cell, i) => {
      cell.addEventListener('mouseenter', () => showInfo(i));
      cell.addEventListener('focusin', () => showInfo(i));
      if (editable) {
        const input = cell.querySelector('input');
        input.addEventListener('input', () => {
          input.value = input.value.replace(/[^0-9a-f]/gi, '').toUpperCase();
          cell.classList.remove('wrong', 'right');
          cell.classList.toggle('zero', valueOf(i) === 0);
          showInfo(i);
        });
        input.addEventListener('blur', () => { input.value = DS.hex(valueOf(i)); });
        cell.classList.add('zero');
      }
    });
    return { cells, info, valueOf };
  }

  function show(el, bytes) {
    const { cells } = build(el, bytes.length, false);
    bytes.forEach((b, i) => {
      cells[i]._v = b;
      cells[i].querySelector('.val').textContent = DS.hex(b);
      cells[i].classList.toggle('zero', b === 0);
    });
  }

  function exercise(el, { target, hints = {}, len = DS.USB_LEN }) {
    const wrap = document.createElement('div');
    el.appendChild(wrap);
    const { cells, valueOf } = build(wrap, len, true);
    const controls = document.createElement('div');
    controls.className = 'controls';
    controls.innerHTML = `<button class="primary" data-a="check">Check</button><button data-a="reset">Reset to zeros</button><button data-a="answer" disabled>Show answer</button>`;
    wrap.appendChild(controls);
    const fb = document.createElement('div');
    fb.className = 'feedback';
    fb.setAttribute('aria-live', 'polite');
    wrap.appendChild(fb);
    const expected = i => target[i] || 0;
    let tries = 0;

    controls.addEventListener('click', e => {
      const a = e.target.dataset.a;
      if (!a) return;
      if (a === 'reset') {
        cells.forEach(c => { c.querySelector('input').value = '00'; c.classList.remove('wrong', 'right'); c.classList.add('zero'); });
        fb.textContent = '';
        return;
      }
      if (a === 'answer') {
        cells.forEach((c, i) => {
          c.querySelector('input').value = DS.hex(expected(i));
          c.classList.toggle('zero', expected(i) === 0);
          c.classList.remove('wrong');
          c.classList.toggle('right', expected(i) !== 0);
        });
        fb.innerHTML = 'Answer shown. Hover the green bytes to see why each one is set. Then reset and rebuild it from memory.';
        return;
      }
      tries++;
      const wrong = [];
      cells.forEach((c, i) => {
        const ok = valueOf(i) === expected(i);
        c.classList.toggle('wrong', !ok);
        c.classList.toggle('right', ok && expected(i) !== 0);
        if (!ok) wrong.push(i);
      });
      if (!wrong.length) {
        fb.innerHTML = `<span style="color:var(--ok)"><strong>Correct.</strong></span> Every byte matches, including all the zeros you left alone.`;
        return;
      }
      const lines = wrong.slice(0, 4).map(i => {
        const f = DS.fieldAt(i);
        const hint = hints[i] || (expected(i) === 0 ? 'should stay 0x00. Nothing in the task asks for this field.' : 'needs a value. Reread the task.');
        return `<li><code>byte ${i}</code> (${f ? f.name : '?'}): ${hint}</li>`;
      });
      fb.innerHTML = `<span style="color:var(--bad)"><strong>${wrong.length} byte${wrong.length > 1 ? 's' : ''} wrong</strong></span> (red outline).<ul>${lines.join('')}</ul>${wrong.length > 4 ? '<p>Fix these first.</p>' : ''}`;
      if (tries >= 3) controls.querySelector('[data-a="answer"]').disabled = false;
    });
  }

  window.HexGrid = { show, exercise };
})();
