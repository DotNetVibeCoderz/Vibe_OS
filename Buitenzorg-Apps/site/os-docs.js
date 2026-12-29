/* ==========================================================================
   Buitenzorg OS Interactive Documentation Portal (site/os-docs.html)
   Built-in Markdown Renderer · Instant Search · Bilingual ID/EN (.id.md) · TOC
   ========================================================================== */

const I18N = {
  id: {
    nav_apps: '← Katalog Apps',
    nav_os: 'Buitenzorg OS',
    nav_docs: 'Dokumentasi OS',
    docs_eyebrow: 'DOKUMENTASI RESMI BUITENZORG OS · 54 PANDUAN (45 NATIVE ID + EN)',
    docs_title: 'Pusat Dokumentasi Teknis Buitenzorg OS.',
    docs_sub: 'Telusuri dan baca langsung seluruh panduan pengguna, tutorial build, Syscall ABI v1, bahasa Blood/C#/Rust/Zig, kontainer wadah, ISO pemasang & AI lokal langsung di sini.',
    search_ph: "Cari panduan atau kata kunci (tekan '/')...",
    footer_note: 'Dokumentasi resmi Buitenzorg OS dari folder Buitenzorg/docs/ — karya Gravicode Studios pimpinan Kang Fadhil (MIT).',
    ft_apps: 'Katalog 130 Apps',
    ft_os: 'Tentang Buitenzorg OS',
    btn_github: 'Lihat Sumber di GitHub ↗',
    btn_os: '← Halaman Buitenzorg OS',
    badge_id: 'Terjemahan Resmi (.id.md)',
    badge_en_fb: 'Referensi Teknis (English)',
    prev: '← Sebelumnya',
    next: 'Berikutnya →',
    copied: 'Kode tersalin ke clipboard!',
    count_fmt: (n, t) => `Menampilkan ${n} dari ${t} dokumen`,
  },
  en: {
    nav_apps: '← App Catalog',
    nav_os: 'Buitenzorg OS',
    nav_docs: 'OS Docs',
    docs_eyebrow: 'OFFICIAL BUITENZORG OS DOCUMENTATION · 54 TECHNICAL GUIDES (EN + ID)',
    docs_title: 'Buitenzorg OS Technical Documentation Hub.',
    docs_sub: 'Search and read the complete user guides, zero-to-app tutorial, Syscall ABI v1, Blood/C#/Rust/Zig toolchains, wadah containers, bootable installer & local LLM docs right here.',
    search_ph: "Search docs or keywords (press '/')...",
    footer_note: 'Official Buitenzorg OS documentation sourced from Buitenzorg/docs/ — created by Gravicode Studios led by Kang Fadhil (MIT).',
    ft_apps: '130+ Apps Catalog',
    ft_os: 'About Buitenzorg OS',
    btn_github: 'View Source on GitHub ↗',
    btn_os: '← Buitenzorg OS Overview',
    badge_id: 'Official Indonesian (.id.md)',
    badge_en_fb: 'Technical Reference (English)',
    prev: '← Previous',
    next: 'Next →',
    copied: 'Code copied to clipboard!',
    count_fmt: (n, t) => `Showing ${n} of ${t} guides`,
  }
};

const state = {
  lang: localStorage.getItem('bz_lang') || 'id',
  theme: localStorage.getItem('bz_theme') || 'dark',
  payload: null,
  slug: 'tutorial',
  search: '',
  slugMap: new Map(),
};

const $ = (s) => document.querySelector(s);
const $$ = (s) => Array.from(document.querySelectorAll(s));
const esc = (s) => String(s ?? '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

function showToast(msg) {
  const t = $('#toast');
  t.textContent = msg;
  t.classList.add('show');
  clearTimeout(t._tm);
  t._tm = setTimeout(() => t.classList.remove('show'), 2000);
}

function openLightbox(src, alt) {
  $('#lightboxImg').src = src;
  $('#lightboxImg').alt = alt || 'Preview';
  $('#lightbox').classList.add('open');
  $('#lightbox').setAttribute('aria-hidden', 'false');
}

function closeLightbox() {
  $('#lightbox').classList.remove('open');
  $('#lightbox').setAttribute('aria-hidden', 'true');
}

function slugifyHeading(txt) {
  return txt.toLowerCase().replace(/[^a-z0-9\s-]/g, '').trim().replace(/\s+/g, '-');
}

function renderInline(raw, docFile) {
  let s = esc(raw);
  // Inline code first (protected with placeholders)
  const codes = [];
  s = s.replace(/`([^`]+)`/g, (_, c) => {
    codes.push(`<code>${c}</code>`);
    return `\u0000CODE${codes.length - 1}\u0000`;
  });
  // Linked image [![alt](img)](href)
  s = s.replace(/\[!\[([^\]]*)\]\(([^)]+)\)\]\(([^)]+)\)/g, (_, alt, img, href) => {
    return `<img src="${img}" alt="${alt}" loading="lazy" data-md-img="1" />`;
  });
  // Plain image ![alt](img)
  s = s.replace(/!\[([^\]]*)\]\(([^)]+)\)/g, (_, alt, img) => {
    return `<img src="${img}" alt="${alt}" loading="lazy" data-md-img="1" />`;
  });
  // Links [text](href)
  s = s.replace(/\[([^\]]+)\]\(([^)]+)\)/g, (_, text, href) => {
    if (href.startsWith('http://') || href.startsWith('https://')) {
      return `<a href="${href}" target="_blank" rel="noopener">${text}</a>`;
    }
    if (href.startsWith('#')) {
      return `<a href="${href}">${text}</a>`;
    }
    // Try resolving sibling .md doc link inside the reader
    const clean = href.split('#')[0].replace(/^\.\//, '').replace(/\.id\.md$/i, '.md');
    const slugCand = clean.replace(/\//g, '-').replace(/\.md$/i, '').toLowerCase();
    if (state.slugMap.has(slugCand)) {
      return `<a href="#${slugCand}" data-doc-link="${slugCand}">${text}</a>`;
    }
    const gh = clean.startsWith('../')
      ? `https://github.com/DotNetVibeCoderz/Vibe_OS/blob/main/Buitenzorg/${clean.slice(3)}`
      : `https://github.com/DotNetVibeCoderz/Vibe_OS/blob/main/Buitenzorg/docs/${clean}`;
    return `<a href="${gh}" target="_blank" rel="noopener">${text}</a>`;
  });
  // Bold + Italic
  s = s.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  s = s.replace(/\*([^*]+)\*/g, '<em>$1</em>');
  // Restore code spans
  s = s.replace(/\u0000CODE(\d+)\u0000/g, (_, idx) => codes[Number(idx)]);
  return s;
}

function renderMarkdown(md, docFile) {
  const lines = md.replace(/\r\n/g, '\n').split('\n');
  const html = [];
  const toc = [];
  let i = 0;

  while (i < lines.length) {
    const line = lines[i];

    // Fenced code block
    if (line.trim().startsWith('```')) {
      const lang = line.trim().slice(3).trim();
      const buf = [];
      i++;
      while (i < lines.length && !lines[i].trim().startsWith('```')) {
        buf.push(lines[i]);
        i++;
      }
      i++;
      const codeStr = buf.join('\n');
      html.push(`<pre><button type="button" class="copy-code-btn" data-copy="${esc(codeStr)}">Copy</button><code class="lang-${esc(lang)}">${esc(codeStr)}</code></pre>`);
      continue;
    }

    // Blank line
    if (!line.trim()) { i++; continue; }

    // Horizontal rule
    if (/^---+$|^\*\*\*+$/.test(line.trim())) {
      html.push('<hr />');
      i++;
      continue;
    }

    // Heading
    const hm = line.match(/^(#{1,4})\s+(.*)$/);
    if (hm) {
      const lvl = hm[1].length;
      const rawT = hm[2].trim();
      const id = 'sec-' + slugifyHeading(rawT);
      if (lvl === 2) toc.push({ id, text: rawT.replace(/[`*_[\]]/g, '') });
      html.push(`<h${lvl} id="${id}">${renderInline(rawT, docFile)}</h${lvl}>`);
      i++;
      continue;
    }

    // Blockquote
    if (line.trim().startsWith('>')) {
      const q = [];
      while (i < lines.length && lines[i].trim().startsWith('>')) {
        q.push(lines[i].trim().replace(/^>\s?/, ''));
        i++;
      }
      html.push(`<blockquote><p>${renderInline(q.join(' '), docFile)}</p></blockquote>`);
      continue;
    }

    // Pipe Table
    if (line.includes('|') && i + 1 < lines.length && /^\s*\|?[\s:-]+\|[\s|:-]*$/.test(lines[i + 1])) {
      const parseRow = (r) => r.trim().replace(/^\|/, '').replace(/\|$/, '').split('|').map((c) => c.trim());
      const headers = parseRow(line);
      i += 2;
      const rows = [];
      while (i < lines.length && lines[i].includes('|') && lines[i].trim()) {
        rows.push(parseRow(lines[i]));
        i++;
      }
      const thead = headers.some(Boolean) ? `<thead><tr>${headers.map((h) => `<th>${renderInline(h, docFile)}</th>`).join('')}</tr></thead>` : '';
      const tbody = `<tbody>${rows.map((r) => `<tr>${r.map((c) => `<td>${renderInline(c, docFile)}</td>`).join('')}</tr>`).join('')}</tbody>`;
      html.push(`<div class="md-table-wrap"><table>${thead}${tbody}</table></div>`);
      continue;
    }

    // Unordered list
    if (/^\s*[-*+]\s+/.test(line)) {
      const items = [];
      while (i < lines.length && /^\s*[-*+]\s+/.test(lines[i])) {
        items.push(`<li>${renderInline(lines[i].replace(/^\s*[-*+]\s+/, ''), docFile)}</li>`);
        i++;
      }
      html.push(`<ul>${items.join('')}</ul>`);
      continue;
    }

    // Ordered list
    if (/^\s*\d+\.\s+/.test(line)) {
      const items = [];
      while (i < lines.length && /^\s*\d+\.\s+/.test(lines[i])) {
        items.push(`<li>${renderInline(lines[i].replace(/^\s*\d+\.\s+/, ''), docFile)}</li>`);
        i++;
      }
      html.push(`<ol>${items.join('')}</ol>`);
      continue;
    }

    // Details / HTML passthrough lines (skip raw <details>/<summary> tags nicely)
    if (/^<\/?(details|summary)/i.test(line.trim())) { i++; continue; }

    // Paragraph (join contiguous plain lines)
    const p = [line.trim()];
    i++;
    while (i < lines.length && lines[i].trim() && !/^(#{1,4}\s|```|>|\s*[-*+]\s|\s*\d+\.\s|---+$)/.test(lines[i]) && !(lines[i].includes('|') && i + 1 < lines.length && /^\s*\|?[\s:-]+\|/.test(lines[i + 1]))) {
      p.push(lines[i].trim());
      i++;
    }
    html.push(`<p>${renderInline(p.join(' '), docFile)}</p>`);
  }

  return { html: html.join('\n'), toc };
}

function applyTheme() {
  document.documentElement.setAttribute('data-theme', state.theme);
  localStorage.setItem('bz_theme', state.theme);
}

function applyLang() {
  document.documentElement.lang = state.lang;
  localStorage.setItem('bz_lang', state.lang);
  $('#langBadge').textContent = state.lang.toUpperCase();
  const dict = I18N[state.lang];
  $$('[data-i18n]').forEach((el) => {
    const k = el.getAttribute('data-i18n');
    if (dict[k]) el.textContent = dict[k];
  });
  $('#docsSearch').placeholder = dict.search_ph;
  renderSidebar();
  renderCurrentDoc(false);
}

function renderSidebar() {
  if (!state.payload) return;
  const q = state.search.trim().toLowerCase();
  const all = state.payload.docs;
  const filtered = q
    ? all.filter((d) =>
        d.titleId.toLowerCase().includes(q) ||
        d.titleEn.toLowerCase().includes(q) ||
        d.summaryId.toLowerCase().includes(q) ||
        d.summaryEn.toLowerCase().includes(q) ||
        d.fileEn.toLowerCase().includes(q) ||
        (state.lang === 'id' ? d.contentId : d.contentEn).toLowerCase().includes(q)
      )
    : all;

  $('#docsCount').textContent = I18N[state.lang].count_fmt(filtered.length, all.length);

  const navHtml = state.payload.categories.map((cat) => {
    const catDocs = filtered.filter((d) => d.category === cat.key);
    if (!catDocs.length) return '';
    const catTitle = state.lang === 'en' ? cat.en : cat.id;
    return `
      <div>
        <div class="docs-cat-title mono">${esc(catTitle)} (${catDocs.length})</div>
        ${catDocs.map((d) => {
          const t = state.lang === 'en' ? d.titleEn : d.titleId;
          const badge = d.hasNativeId ? 'ID·EN' : 'EN';
          return `<button type="button" class="docs-nav-item ${d.slug === state.slug ? 'active' : ''}" data-slug="${d.slug}">
            <span>${esc(t)}</span>
            <span class="docs-id-dot mono">${badge}</span>
          </button>`;
        }).join('')}
      </div>
    `;
  }).join('');

  $('#docsNav').innerHTML = navHtml || `<p style="padding:12px;font-size:13px;color:var(--ink-3)">No matching documentation.</p>`;
}

function renderCurrentDoc(scrollTop = true) {
  if (!state.payload) return;
  const docs = state.payload.docs;
  const idx = Math.max(0, docs.findIndex((d) => d.slug === state.slug));
  const doc = docs[idx];
  state.slug = doc.slug;

  const isId = state.lang === 'id';
  const md = isId ? doc.contentId : doc.contentEn;
  const file = isId ? doc.fileId : doc.fileEn;
  const gh = isId ? doc.githubId : doc.githubEn;
  const dict = I18N[state.lang];
  const langBadge = (isId && doc.hasNativeId) ? dict.badge_id : dict.badge_en_fb;

  $('#docMetaBar').innerHTML = `
    <div style="display:flex;align-items:center;gap:10px;flex-wrap:wrap">
      <span class="eyebrow-pill mono">Buitenzorg/docs/${esc(file)}</span>
      <span class="arch-tag mono" style="font-size:11px">${esc(langBadge)}</span>
    </div>
    <div style="display:flex;gap:10px;flex-wrap:wrap">
      <a href="buitenzorg-os.html" class="chip-btn" style="font-size:12px">${esc(dict.btn_os)}</a>
      <a href="${gh}" target="_blank" rel="noopener" class="chip-btn chip-accent" style="font-size:12px">${esc(dict.btn_github)}</a>
    </div>
  `;

  const { html, toc } = renderMarkdown(md, file);
  const tocEl = $('#docToc');
  if (toc.length >= 2) {
    tocEl.style.display = 'flex';
    tocEl.innerHTML = toc.map((h) => `<a href="#${h.id}">${esc(h.text)}</a>`).join('');
  } else {
    tocEl.style.display = 'none';
  }
  $('#docContent').innerHTML = html;

  const prev = idx > 0 ? docs[idx - 1] : null;
  const next = idx + 1 < docs.length ? docs[idx + 1] : null;
  $('#docPager').innerHTML = `
    ${prev ? `<button type="button" class="cta-secondary" data-slug="${prev.slug}" style="padding:10px 18px;font-size:13px">${esc(dict.prev)}: ${esc(isId ? prev.titleId : prev.titleEn)}</button>` : '<span></span>'}
    ${next ? `<button type="button" class="cta-secondary" data-slug="${next.slug}" style="padding:10px 18px;font-size:13px">${esc(isId ? next.titleId : next.titleEn)} ${esc(dict.next)}</button>` : ''}
  `;

  // Sync sidebar active item
  $$('.docs-nav-item').forEach((b) => b.classList.toggle('active', b.dataset.slug === doc.slug));
  if (scrollTop) window.scrollTo({ top: 0, behavior: 'smooth' });
}

function selectDoc(slug, pushHash = true) {
  if (!state.slugMap.has(slug)) return;
  state.slug = slug;
  if (pushHash) history.replaceState(null, '', '#' + slug);
  renderCurrentDoc(true);
}

async function init() {
  applyTheme();

  $('#themeToggle').addEventListener('click', () => {
    state.theme = state.theme === 'dark' ? 'light' : 'dark';
    applyTheme();
  });
  $('#langToggle').addEventListener('click', () => {
    state.lang = state.lang === 'id' ? 'en' : 'id';
    applyLang();
  });

  const menuBtn = $('#menuToggle'), drawer = $('#mobileDrawer');
  menuBtn.addEventListener('click', () => {
    const open = drawer.classList.toggle('open');
    menuBtn.classList.toggle('open', open);
    menuBtn.setAttribute('aria-expanded', String(open));
    drawer.setAttribute('aria-hidden', String(!open));
  });

  $('#docsSearch').addEventListener('input', (e) => {
    state.search = e.target.value;
    renderSidebar();
  });

  document.addEventListener('keydown', (e) => {
    if (e.key === '/' && document.activeElement !== $('#docsSearch')) {
      e.preventDefault();
      $('#docsSearch').focus();
    } else if (e.key === 'Escape') {
      closeLightbox();
    }
  });

  document.addEventListener('click', (e) => {
    const navBtn = e.target.closest('[data-slug]');
    if (navBtn) {
      selectDoc(navBtn.dataset.slug);
      return;
    }
    const docLink = e.target.closest('[data-doc-link]');
    if (docLink) {
      e.preventDefault();
      selectDoc(docLink.dataset.docLink);
      return;
    }
    const copyBtn = e.target.closest('.copy-code-btn');
    if (copyBtn) {
      navigator.clipboard?.writeText(copyBtn.dataset.copy || '');
      showToast(I18N[state.lang].copied);
      return;
    }
    const mdImg = e.target.closest('img[data-md-img="1"]');
    if (mdImg) {
      openLightbox(mdImg.src, mdImg.alt);
    }
  });

  $('#lightboxClose').addEventListener('click', closeLightbox);
  $('#lightbox').addEventListener('click', (e) => { if (e.target.id === 'lightbox') closeLightbox(); });

  window.addEventListener('hashchange', () => {
    const h = location.hash.replace(/^#/, '').toLowerCase();
    if (state.slugMap.has(h)) selectDoc(h, false);
  });

  try {
    const res = await fetch('data/os-docs.json');
    state.payload = await res.json();
    state.payload.docs.forEach((d) => state.slugMap.set(d.slug, d));
    const initial = location.hash.replace(/^#/, '').toLowerCase();
    if (initial && state.slugMap.has(initial)) state.slug = initial;
  } catch (err) {
    $('#docContent').innerHTML = '<p>Failed to load os-docs.json.</p>';
    return;
  }

  applyLang();
}

init();
