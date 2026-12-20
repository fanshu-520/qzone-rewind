"use strict";
const $ = (q) => document.querySelector(q);
const escapeText = (s) =>
  String(s ?? "").replace(
    /[<>&'"]/g,
    (c) => ({ "<": "&lt;", ">": "&gt;", "&": "&amp;", "'": "&#39;", '"': "&quot;" })[c]
  );
const fmt = (n) => Number(n || 0).toLocaleString("zh-CN");
const glyphs = {
  archive: "M4 4h16v4H4zM5 8v12h14V8m-9 4h4",
  home: "M3 10l9-7 9 7v10h-6v-6H9v6H3z",
  history: "M3 12a9 9 0 1 0 2.5-6.2L3 8m0-5v5h5M12 7v5l3 2",
  photo:
    "M5 3h14a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2zM3 16l5-5 5 5 3-3 5 5M16 8a1.5 1.5 0 1 1-3 0 1.5 1.5 0 1 1 3 0z",
  scan: "M4 9V4h5m6 0h5v5m0 6v5h-5M9 20H4v-5M3 12h18",
  import: "M3 7V5h7l2 2h9v13H3zM12 9v8m-3-3 3 3 3-3",
  cloud: "M6 17a5 5 0 0 1-1-9 7 7 0 0 1 13 1 4 4 0 0 1 0 8M12 12v9m-4-4 4 4 4-4",
  export: "M4 14v6h16v-6M12 3v13m-4-4 4 4 4-4",
  search: "M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0zm-2 5 6 6",
  right: "M9 5l7 7-7 7",
  left: "M15 5l-7 7 7 7",
  arrow: "M4 12h16m-6-6 6 6-6 6",
  close: "M6 6l12 12M18 6 6 18",
  check: "M4 13l5 5L20 6",
  add: "M4 12h16M12 4v16",
  person: "M16 8a4 4 0 1 1-8 0 4 4 0 1 1 8 0zM4 21v-2a8 5 0 0 1 16 0v2",
  message: "M5 4h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9l-5 3V6a2 2 0 0 1 1-2zM8 9h9m-9 4h6",
  paper: "M5 3h11l4 4v14H5zM15 3v5h5M9 12h7m-7 4h5",
  bits: "M4 4h6v6H4zM15 3l6 3-3 6-6-3zM4 14h6v6H4zm10 1h6v6h-6z",
  lock: "M5 10h14v11H5zM8 10V7a4 4 0 1 1 8 0v3m-4 4v3",
  heart: "M20 6a5 5 0 0 0-8 1A5 5 0 0 0 3 10c0 4 9 10 9 10s9-6 9-10q0-2-1-4z",
  tune: "M3 7h4m4 0h10M3 17h10m4 0h4M11 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0zm6 10a2 2 0 1 1-4 0 2 2 0 1 1 4 0z",
  dots: "M4 6h16M4 12h16M4 18h16",
  help: "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0zm-12-3a3 3 0 1 1 5 2.3c-1 .7-2 1.2-2 2.7m0 3h.01",
  sort: "M7 20V4L3 8m14-4v16l4-4",
  clock: "M21 12a9 9 0 1 1-18 0 9 9 0 1 1 18 0zm-9-5v5l4 2",
  zoom: "M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0zm-2 5 6 6M7 10h6m-3-3v6"
};
function icon(name) {
  return `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="${glyphs[name]}"/></svg>`;
}
function art(id, cls = "") {
  const key = ["lake", "shore", "school"].includes(id) ? id : "lake";
  return `<svg class="art ${cls}" viewBox="0 0 640 400" preserveAspectRatio="xMidYMid slice" aria-hidden="true"><use href="#${key}"/></svg>`;
}
function btn(action, text, glyph = "", cls = "", extra = "") {
  return `<button type="button" class="btn ${cls}" data-do="${action}" ${extra}>${glyph ? icon(glyph) : ""}${escapeText(text)}</button>`;
}
const data = JSON.parse($("#book").textContent);
const desktop = data == null;
let app = { book: data, online: false, sessions: [], match: false };
let book = data;
let demo = false;
let current = "clue",
  filter = "all",
  year = "",
  search = "",
  reversed = false,
  limit = 24;
let queue = [],
  shownPhotos = [],
  shownIndex = 0,
  opened = null,
  lastFocus = null,
  toastTimer;
const views = {
  clue: ["说说线索", "history", "从互动里留下的文字和照片，找回可能已经删掉的说说。"],
  post: ["存档原帖", "paper", "有原帖记录的说说单独保存，可能相关的互动可在详情中核对。"],
  photo: ["照片", "photo", "按文件内容去重，点开可查看本地大图与关联记录。"],
  fragment: ["零散线索", "bits", "原文不完整的互动和配图。每条单独保留，不推定发帖人。"],
  board: ["留言板", "message", "跨来源的同一条留言只展示一次，原始记录仍可核对。"],
  activity: ["全部来源", "archive", "包含互动、原帖、留言和旧版重建记录，保留每一份依据。"]
};
const canEdit = () => desktop && !demo;
function toast(text, error = false) {
  clearTimeout(toastTimer);
  const el = $("#toast");
  el.textContent = text;
  el.className = error ? "error" : "";
  el.hidden = false;
  toastTimer = setTimeout(() => (el.hidden = true), error ? 9500 : 3700);
}
function dialog(content, cls = "") {
  const panel = $("#panel");
  if (!panel.open) lastFocus = document.activeElement;
  panel.className = cls;
  panel.innerHTML = content;
  if (!panel.open) panel.showModal();
  panel.scrollTop = 0;
}
function closePanel() {
  $("#panel").close();
  opened = null;
  lastFocus?.focus({ preventScroll: true });
}
function panelTitle(title, subtitle = "") {
  return `<div class="dialog-title"><div><h2>${escapeText(title)}</h2>${subtitle ? `<p>${escapeText(subtitle)}</p>` : ""}</div>${btn("close", "", "close", "square light", 'aria-label="关闭"')}</div>`;
}
function jump(view = "clue") {
  current = view;
  filter = "all";
  year = "";
  search = "";
  reversed = false;
  limit = 24;
  paint();
  window.scrollTo(0, 0);
}
function navButton(key, name, glyph, value = "", cls = "") {
  return `<button data-do="${key}" class="nav-btn ${cls}">${icon(glyph)}${escapeText(name)}${value !== "" ? `<small>${fmt(value)}</small>` : ""}</button>`;
}
function welcome() {
  $("#nav").innerHTML =
    `<p class="nav-label">开始使用</p>${navButton("home", "首页", "home", "", "on")}${navButton("import", "导入旧档案", "import")}${navButton("example", "体验示例", "photo")}`;
  $("#bottom").innerHTML =
    `${navButton("help", "使用说明", "help")}${navButton("settings", "账号与设置", "tune")}`;
  $("#top").innerHTML =
    `<div class="local">${icon("lock")}资料仅存本机</div><div class="actions">${btn("help", "使用说明", "help", "text")}</div>`;
  $("#main").innerHTML = `
    <div class="welcome">
      <section class="hero">
        <div class="landscape">${art("lake")}</div>
        <div class="intro">
          <div class="overline">QZONE REWIND<i></i></div>
          <h1>捡回那些年，<br>你说过的话<span>。</span></h1>
          <p>从旧互动里，找到被删说说留下的文字和照片。<br>整理成一份可以离线翻阅的私人档案。</p>
          <div class="actions">${btn("login", "扫码登录 QQ", "scan", "primary large")}${btn("import", "导入旧档案", "import", "large")}</div>
        </div>
      </section>
      <div class="section-head"><h2>从一段旧时光开始</h2>${btn("example", "看看示例档案", "arrow", "text reverse")}</div>
      <div class="steps">
        ${[
          ["scan", "扫码登录", "只读取登录账号自己的空间"],
          ["cloud", "抓取记录", "逐页保存，暂停后可以继续"],
          ["tune", "清洗归类", "合并重复线索，标注归属存疑"],
          ["photo", "重建档案", "核对证据，保存本地照片"]
        ]
          .map(
            ([i, t, p], n) =>
              `<div><div class="step-top"><b>${icon(i)}</b><small>0${n + 1}</small></div><h3>${t}</h3><p>${p}</p></div>`
          )
          .join("")}
      </div>
      <p class="notice">${icon("help")}只有仍能读取的痕迹可以重建。无法保证找回所有已删内容，也不会向空间重新发布。</p>
    </div>`;
}
function label(c) {
  const review = c.review?.mark;
  if (review)
    return (
      { mine: ["已认领", "mine"], other: ["已标为他人", "muted"], unsure: ["存疑 · 已核对", "amber"] }[
        review
      ] || ["存疑", "amber"]
    );
  if (c.type === "board") return ["留言", "muted"];
  if (c.type === "activity") return [c.kind, "muted"];
  return (
    {
      mine: ["本人原帖", "mine"],
      alias: ["存疑 · 昵称吻合", "amber"],
      other: ["存疑 · 其他署名", "muted"],
      forward: ["存疑 · 转发", "muted"],
      unknown: ["存疑 · 作者不明", "amber"]
    }[c.attribution] || ["存疑", "amber"]
  );
}
function badge(c) {
  const [text, cls] = label(c);
  return `<span class="badge ${cls}">${escapeText(text)}</span>`;
}
function ready(p) {
  return (
    p &&
    (((p.state === "ok" || p.state === "linked") &&
      /^photos\/[a-f0-9]{64}\.(png|jpg|webp|gif)$/.test(p.file) &&
      /^thumbs\/[a-f0-9]{64}\.jpg$/.test(p.thumb)) ||
      (demo && p.state === "art"))
  );
}
function safeImage(id, large = false) {
  const photo = book.photos[id];
  if (!ready(photo)) return `<span class="missing">${icon("photo")}未缓存</span>`;
  if (demo && photo.state === "art") return art(photo.file);
  return `<img ${large ? "" : 'loading="lazy"'} draggable="false" src="${large ? photo.file : photo.thumb}" alt="档案照片">`;
}
function photos(ids, max = 4) {
  const good = ids.filter((i) => ready(book.photos[i]));
  const rest = ids.length - good.length;
  if (!good.length)
    return rest ? `<span class="missing-tag">${icon("photo")}${rest} 个图片地址未缓存</span>` : "";
  return `<div class="pics p${Math.min(good.length, max, 4)}">${good
    .slice(0, max)
    .map(
      (n, i) =>
        `<button type="button" data-image="${n}" aria-label="查看图片 ${i + 1}">${safeImage(n)}${i === max - 1 && good.length > max ? `<b>+${good.length - max}</b>` : ""}</button>`
    )
    .join("")}</div>`;
}
function stamp(c) {
  return c.date ? `${c.accuracy === "estimated" ? "约 " : ""}${escapeText(c.date)}` : "时间不详";
}
function indexes() {
  if (!book) return;
  book.similar = new Map();
  book.cards.forEach((c, i) => {
    c.index = i;
    if (c.body && (c.type === "clue" || c.type === "post")) {
      if (!book.similar.has(c.body)) book.similar.set(c.body, []);
      book.similar.get(c.body).push(c);
    }
  });
  book.albums = book.photos.map((p, id) => ({ p, id, related: [] }));
  for (const c of book.cards) for (const n of c.pictures) book.albums[n].related.push(c);
  book.albums = book.albums
    .filter((x) => ready(x.p))
    .map((x) => {
      x.date = x.related[0]?.date || "";
      return x;
    })
    .sort((a, b) => b.date.localeCompare(a.date));
  book.sources = book.rows
    .map((r, i) => ({ ...r, index: i, type: "activity", title: r.actor, evidence: [i] }))
    .sort((a, b) => b.date.localeCompare(a.date));
}
function paint() {
  if (!book) {
    welcome();
    return;
  }
  const s = book.stats;
  const counts = [s.clues, s.originals, s.files, s.fragments, s.messages, book.rows.length];
  $("#nav").innerHTML =
    `<p class="nav-label">我的档案</p>` +
    Object.entries(views)
      .map(([key, [title, glyph]], i) =>
        navButton(key, title, glyph, counts[i], key === current ? "on" : "")
      )
      .join("");
  $("#bottom").innerHTML =
    `<div class="side-account">${icon("lock")}<div><strong>${demo ? "示例档案" : desktop ? "本机档案" : "离线档案"}</strong><small>${escapeText(book.account)}</small></div></div>` +
    navButton("help", "使用说明", "help") +
    (demo
      ? navButton("leave", "退出示例", "left")
      : desktop
        ? navButton("settings", "账号与设置", "tune")
        : "");
  $("#top").innerHTML = `
    <label class="search">${icon("search")}<input id="search" type="search" placeholder="在${views[current][0]}中搜索" value="${escapeText(search)}" aria-label="搜索当前分类"><kbd>Ctrl K</kbd></label>
    <div class="actions">${
      demo
        ? btn("leave", "退出示例", "left")
        : desktop
          ? btn("import", "导入", "import", "text") +
            btn("export", "导出档案", "export") +
            (app.match
              ? btn("capture", "抓取记录", "cloud", "primary")
              : btn("login", "扫码登录", "scan", "primary"))
          : `<span class="local">${icon("lock")}离线阅读</span>`
    }</div>`;
  const [title, , description] = views[current];
  let summary = "";
  if (current === "clue") {
    const n = book.cards.filter((c) => c.type === "clue" && c.attribution === "alias" && !c.review).length;
    summary = `<p><strong>${fmt(s.clues)}</strong> 条待查线索<span> / </span><strong>${fmt(n)}</strong> 条昵称吻合<span> / </span><strong>${fmt(s.files)}</strong> 张本地照片</p>`;
  }
  if (current === "photo")
    summary = `<p>已缓存 <strong>${fmt(s.files)}</strong> 份文件，覆盖 ${fmt(s.available)} / ${fmt(s.links)} 个图片地址</p>`;
  const action = !canEdit()
    ? ""
    : current === "photo"
      ? btn("cache", "缓存图片", "cloud")
      : current === "clue"
        ? btn("aliases", book.aliases.length ? "曾用昵称" : "添加曾用昵称", "person")
        : "";
  $("#main").innerHTML =
    `${demo ? `<div class="example">示例模式 · 内容与插画均为虚构，仅用于体验</div>` : ""}
    <div class="collection-head">
      <div class="head-text"><h1>${title}</h1>${summary || `<p>${description}</p>`}</div>
      ${action}
    </div>
    ${current === "clue" && !book.aliases.length && canEdit() ? `<button class="tip" data-do="aliases">${icon("person")}填入曾用昵称，优先找出可能属于你的摘录。${icon("right")}</button>` : ""}
    <div id="tools"></div>
    <div id="result"></div>`;
  refresh();
}

function filterSet() {
  if (current === "clue")
    return [
      ["all", "全部"],
      ["alias", "昵称吻合"],
      ["mine", "已认领"],
      ["media", "有图"],
      ["forward", "转发"],
      ["other", "其他署名"],
      ["unknown", "作者不明"],
      ["unsure", "已标存疑"]
    ];
  if (current === "activity")
    return [
      ["all", "全部"],
      ...["点赞", "评论", "转发", "留言", "访问", "其他", "原帖", "旧版重建"].map((t) => [t, t])
    ];
  if (current === "photo")
    return [
      ["all", "全部"],
      ["clue", "说说线索"],
      ["post", "原帖"],
      ["fragment", "零散线索"]
    ];
  if (current === "fragment")
    return [
      ["all", "全部"],
      ["media", "已有图片"],
      ["mine", "已认领"],
      ["unsure", "已标存疑"]
    ];
  return [
    ["all", "全部"],
    ["media", "已有图片"]
  ];
}
function bodyMatches(item, q) {
  return (
    !q ||
    [item.body, item.title, item.review?.note, item.action, item.actor, item.source].some(
      (s) => s && s.toLowerCase().includes(q)
    )
  );
}
function matches(item, f) {
  if (f === "all") return true;
  if (f === "media") return item.pictures.some((i) => ready(book.photos[i]));
  if (current === "photo") return item.related.some((c) => c.type === f);
  if (current === "activity") return item.kind === f;
  return (item.review?.mark || item.attribution) === f;
}
function refresh() {
  const source =
    current === "photo"
      ? book.albums
      : current === "activity"
        ? book.sources
        : book.cards.filter((c) => c.type === current);
  const q = search.trim().toLowerCase();
  const query = source.filter(
    (x) => !q || (current === "photo" ? x.related.some((c) => bodyMatches(c, q)) : bodyMatches(x, q))
  );
  const all = query.filter((x) => matches(x, filter));
  const byYear = new Map();
  all.forEach((item) => {
    let y = item.date.slice(0, 4) || "?";
    byYear.set(y, (byYear.get(y) || 0) + 1);
  });
  if (year && !byYear.has(year)) year = "";
  queue = !year ? all : all.filter((x) => (x.date.slice(0, 4) || "?") === year);
  if (reversed) queue = queue.slice().reverse();
  $("#tools").innerHTML = `
    <div class="filters">${filterSet()
      .map(
        ([key, title]) =>
          `<button data-filter="${key}" class="${key === filter ? "chosen" : ""}">${title}</button>`
      )
      .join("")}</div>
    <div class="sort-row"><select id="year" aria-label="年份"><option value="">全部年份</option>
     ${[...byYear].map(([y, n]) => `<option ${year === y ? "selected" : ""} value="${escapeText(y)}">${y === "?" ? "时间不详" : escapeText(y) + " 年"} (${fmt(n)})</option>`).join("")}</select>
    ${btn("sort", reversed ? "最早在前" : "最近在前", "sort", "text")}</div>`;
  const few = queue.slice(0, limit);
  const more = queue.length - limit;
  let output = "";
  if (current === "photo") {
    output = `<div class="album">${few
      .map(
        ({ id, related, date }) =>
          `<button class="tile" data-image="${id}" aria-label="查看照片">${safeImage(id)}<span>${escapeText(date?.slice(0, 10) || "时间不详")}${related.length > 1 ? ` · ${related.length} 条` : ""}</span></button>`
      )
      .join("")}</div>`;
  } else {
    let lastYear = "";
    for (const c of few) {
      const y = c.date.slice(0, 4) || "?";
      if (lastYear !== y)
        output += `<div class="year-mark"><b>${y === "?" ? "时间不详" : escapeText(y)}</b><i></i><small>${fmt(byYear.get(y))} 条</small></div>`;
      output += card(c);
      lastYear = y;
    }
  }
  if (!queue.length) output = emptyState(source.length);
  else if (more > 0)
    output += `<div class="load">${btn("more", `继续查看 · 还有 ${fmt(more)} ${current === "photo" ? "张" : "条"}`, "add")}</div>`;
  else if (queue.length > 3)
    output += `<p class="end">已显示全部 ${fmt(queue.length)} ${current === "photo" ? "张照片" : "条记录"}</p>`;
  $("#result").className = current === "photo" ? "" : "timeline";
  $("#result").innerHTML = output;
}
function emptyState(n) {
  if (n)
    return `<div class="empty">${icon("search")}<h3>没有匹配的记录</h3><p>试试其他年份、关键词或归属。</p>${btn("reset", "清除筛选")}</div>`;
  if (current === "photo")
    return `<div class="empty">${icon("photo")}<h3>还没有本地照片</h3><p>旧地址可能已经过期。先读取原帖和互动，再尝试缓存图片。</p>
    ${canEdit() ? btn("cache", "管理图片", "cloud") : ""}</div>`;
  return `<div class="empty">${icon("archive")}<h3>这里还没有记录</h3><p>部分历史内容可能没有留下可读取的痕迹。</p>
    ${canEdit() ? (app.match ? btn("capture", "抓取记录", "cloud", "primary") : btn("login", "扫码登录", "scan", "primary")) : ""}</div>`;
}
function card(c) {
  const activity = c.type === "activity",
    isPost = c.type === "post",
    board = c.type === "board",
    fragment = c.type === "fragment";
  const extra = activity
    ? c.source
    : board
      ? c.title || "未署名"
      : isPost
        ? "发帖"
        : fragment
          ? book.rows[c.evidence[0]].kind
          : "最早线索";
  const rows = c.evidence.map((i) => book.rows[i]);
  const likes = rows.filter((r) => r.kind === "点赞").length;
  const comments = rows.filter((r) => r.kind === "评论").length;
  const proof = [
    likes ? `${icon("heart")}${fmt(likes)} 次点赞` : "",
    comments ? `${icon("message")}${fmt(comments)} 条评论` : ""
  ]
    .filter(Boolean)
    .join("");
  const fallback = isPost ? "图片说说" : fragment ? "原文未保留" : "没有可读的文字";
  const detail = activity ? `data-trace="${c.index}"` : `data-card="${c.index}"`;
  return `<article class="card ${activity || board ? "compact" : ""}">
    <div class="card-head"><div>${badge(c)}<span class="small">${escapeText(extra)}</span></div><time>${stamp(c)}</time></div>
    <button class="body-text" ${detail}>${activity && c.title ? `<strong>${escapeText(c.title)} · </strong>` : ""}${escapeText(c.body || fallback)}</button>
    ${photos(c.pictures)}
    ${c.review?.note ? `<p class="note">${escapeText(c.review.note)}</p>` : ""}
    <div class="card-footer"><div class="counts">${proof || escapeText(c.type === "clue" ? c.title || "未署名" : activity ? c.action : "")}</div>
      <button class="inspect" ${detail}>${activity ? "查看记录" : board ? "核对来源" : `查看 ${fmt(c.evidence.length)} 条依据`}${icon("right")}</button>
    </div>
  </article>`;
}
function traceLine(row, index, standalone = false) {
  const canDetach =
    canEdit() &&
    ["点赞", "评论", "转发"].includes(row.kind) &&
    (row.detached || (!standalone && opened?.evidence.length > 1));
  return `<div class="trace">
    <div><b>${escapeText(row.kind)}</b> ${escapeText(row.actor || "")}<time>${stamp(row)}</time></div>
    <p>${escapeText(row.body || "未留下文字")}</p>
    ${photos(row.pictures, 8)}
    <div class="source"><span>${escapeText(row.source)}${row.action ? " · " + escapeText(row.action) : ""} ${row.rawDate ? " · " + escapeText(row.rawDate) : ""}</span>
      ${canDetach ? `<button class="inspect" data-split="${index}">${row.detached ? "恢复自动关联" : "单独保留"}</button>` : ""}</div>
  </div>`;
}
function showTrace(index) {
  opened = null;
  const r = book.rows[index];
  if (r) dialog(panelTitle("来源记录", "保留互动方、原文与时间依据") + traceLine(r, index, true));
}
function review(c) {
  if (c.type !== "clue" && c.type !== "fragment") return "";
  if (!canEdit())
    return c.review
      ? `<div class="review">核对记录　${badge(c)}<p>${escapeText(c.review.note)}</p></div>`
      : "";
  return `<div class="review">
    <h3>这条是你发的吗？</h3>
    <textarea aria-label="核对备注" id="note" rows="2" maxlength="500" placeholder="写下你还记得的事（可选）">${escapeText(c.review?.note || "")}</textarea>
    <div class="actions">${[
      ["mine", "是我的"],
      ["other", "是他人的"],
      ["unsure", "存疑"]
    ]
      .map(([k, v]) =>
        btn(
          "review",
          v,
          c.review?.mark === k ? "check" : "",
          c.review?.mark === k ? "primary" : "",
          `data-mark="${k}"`
        )
      )
      .join("")}
      ${c.review ? btn("review", "撤销标记", "", "text", 'data-mark="reset"') : ""}</div>
  </div>`;
}
function alsoSeen(c) {
  if (!["clue", "post"].includes(c.type) || !c.body) return "";
  const others = (book.similar.get(c.body) || []).filter((x) => x !== c);
  if (!others.length) return "";
  return (
    '<section class="similar"><h3>还有 ' +
    fmt(others.length) +
    " 条相同文字</h3>" +
    '<p class="soft">时间、署名或编号不够吻合，暂时分开。可以打开记录对照。</p>' +
    others
      .slice(0, 12)
      .map(
        (x) =>
          '<button class="btn" data-card="' +
          x.index +
          '">' +
          stamp(x) +
          "　" +
          views[x.type][0] +
          icon("right") +
          "</button>"
      )
      .join("") +
    "</section>"
  );
}
function showCard(index) {
  const c = book.cards[index];
  if (!c) return;
  opened = c;
  const display = c.type === "clue" || c.type === "fragment";
  const span = !display
    ? ""
    : `<p class="range">${icon("clock")}最早线索 ${stamp(c)}${c.last && c.last !== c.date ? `　至　${escapeText(c.last)}` : ""}</p>`;
  dialog(
    panelTitle(views[c.type][0], display ? "互动时间仅供定位，无法证明这条说说已经删除。" : "") +
      `<div class="detail-head">${badge(c)}<strong>${escapeText(c.title || "")}</strong></div>
     <p class="detail-body">${escapeText(c.body || "这条记录没有留下文字。")}</p>
     ${photos(c.pictures, 120)}${span}
     <div class="why">${escapeText(c.reason)}${c.join ? `<br>关联依据为${escapeText(c.join)}。` : ""}</div>
     ${alsoSeen(c)}${review(c)}
     <h3 class="evidence-title">来源记录 <small>${c.evidence.length}</small></h3>
     <div id="proof"></div>`,
    "detail"
  );
  showProof(24);
}
function showProof(n) {
  if (!opened) return;
  $("#proof").innerHTML =
    opened.evidence
      .slice(0, n)
      .map((i) => traceLine(book.rows[i], i))
      .join("") +
    (opened.evidence.length > n ? btn("proof", "继续查看依据", "add", "", `data-limit="${n + 40}"`) : "");
}
function photoOpen(id) {
  if (!ready(book.photos[id])) return;
  const candidates =
    opened?.pictures || (current === "photo" ? queue.map((x) => x.id) : book.albums.map((x) => x.id));
  shownPhotos = candidates.filter((n) => ready(book.photos[n]));
  if (!shownPhotos.includes(id)) shownPhotos = [id];
  shownIndex = shownPhotos.indexOf(id);
  showLight();
}
function showLight() {
  const id = shownPhotos[shownIndex],
    p = book.photos[id];
  const related = book.albums.find((x) => x.id === id)?.related || [];
  const light = $("#light");
  light.innerHTML = `<div class="light-top"><span>${shownIndex + 1} / ${shownPhotos.length}　${p.width && p.height ? `${p.width} × ${p.height}` : ""}</span><div class="actions">
    ${btn("zoom", "", "zoom", "square", 'aria-label="切换缩放"')}${btn("dark-close", "", "close", "square", 'aria-label="关闭图片"')}</div></div>
    <div class="frame" data-do="zoom">${safeImage(id, true)}</div>
    ${shownPhotos.length > 1 ? btn("prev", "", "left", "square prev", 'aria-label="上一张"') + btn("next", "", "right", "square next", 'aria-label="下一张"') : ""}
    <div class="light-bottom">${related
      .slice(0, 4)
      .map(
        (c) =>
          `<button data-related="${c.index}">${escapeText(c.date.slice(0, 10))}　${escapeText((c.body || views[c.type][0]).slice(0, 38))}${icon("right")}</button>`
      )
      .join("")}</div>`;
  if (!light.open) light.showModal();
}
function slide(dir) {
  shownIndex = (shownIndex + dir + shownPhotos.length) % shownPhotos.length;
  showLight();
}
const disclaimer =
  "本项目仅供研究与学习交流。请遵守法律法规，仅处理本人或已获明确授权的资料。严禁将本工具用于任何非法用途。使用本工具产生的一切后果，包括因非法使用产生的全部法律责任，均由使用者自行承担。";

function help() {
  dialog(
    panelTitle("使用说明") +
      `<div class="prose">
    <h3>可以找回哪些内容？</h3>
    <p>点赞、评论、转发中可能还留有说说的摘录或图片。没有痕迹的内容无法重建。无法在原帖中匹配到的摘录，也可能受可见范围、时间或抓取进度影响。</p>
    <h3>如何核对归属？</h3>
    <p>原帖账号一致才会自动标为本人。旧昵称只代表可能吻合。点开每条依据，查看是谁在何时互动，区分引用和本人原文。${canEdit() ? "可以手动认领、标为他人或存疑。误关联的互动可选“单独保留”。" : ""}</p>
    <h3>日期和图片</h3>
    <p>“约”表示根据采集时间推算的日期。线索按互动时间排列。失效链接、权限限制和占位图不会计入可用照片。相同文件只在相册显示一次。</p>
    <h3>免责声明</h3>
    <p>${escapeText(disclaimer)}</p>
    <h3>本机隐私</h3>
    <p>${desktop ? "使用官方登录页，浏览器独立保存登录状态。导入和查阅不需要联网。只有主动登录、抓取或缓存才会请求腾讯服务。" : "阅读器仅加载同目录下的本地图片。"}档案含私人文字和照片，请妥善保管。</p>
  </div>`
  );
}

function handle(action, target) {
  if (action === "home") {
    jump();
    return;
  }
  if (Object.hasOwn(views, action)) {
    if (book) jump(action);
    return;
  }
  switch (action) {
    case "help":
      return help();
    case "close":
      closePanel();
      return;
    case "reset":
      jump(current);
      return;
    case "sort":
      reversed = !reversed;
      limit = 24;
      refresh();
      return;
    case "more":
      limit += 48;
      refresh();
      return;
    case "proof":
      showProof(Number(target.dataset.limit));
      return;
    case "dark-close":
      $("#light").close();
      return;
    case "zoom":
      $(".frame")?.classList.toggle("zoom");
      return;
    case "next":
      slide(1);
      return;
    case "prev":
      slide(-1);
      return;
    default:
      if (desktop) studio(action, target);
  }
}
document.addEventListener("click", (e) => {
  const target = e.target.closest("button,[data-do]");
  if (!target) return;
  const d = target.dataset;
  if (d.do) handle(d.do, target);
  else if (d.filter) {
    filter = d.filter;
    limit = 24;
    refresh();
  } else if (d.card !== undefined) showCard(Number(d.card));
  else if (d.trace !== undefined) showTrace(Number(d.trace));
  else if (d.image !== undefined) photoOpen(Number(d.image));
  else if (d.related !== undefined) {
    $("#light").close();
    showCard(Number(d.related));
  } else if (d.split !== undefined && canEdit()) {
    const key = book.rows[Number(d.split)]?.key;
    if (key) {
      closePanel();
      send("detach", { key });
    }
  }
});
document.addEventListener("input", (e) => {
  if (e.target.id === "search") {
    search = e.target.value;
    limit = 24;
    refresh();
  }
});
document.addEventListener("change", (e) => {
  if (e.target.id === "year") {
    year = e.target.value;
    limit = 24;
    refresh();
  }
});
document.addEventListener("keydown", (e) => {
  if ($("#light").open && ["ArrowLeft", "ArrowRight"].includes(e.key)) {
    e.preventDefault();
    slide(e.key === "ArrowRight" ? 1 : -1);
  } else if (
    e.key.toLowerCase() === "k" &&
    (e.ctrlKey || e.metaKey) &&
    !$("dialog[open]") &&
    $("#search")
  ) {
    e.preventDefault();
    $("#search").focus();
  }
});
$("#panel").addEventListener("cancel", () => (opened = null));
for (const name of ["#panel", "#light"])
  $(name).addEventListener("click", (e) => {
    if (e.target !== e.currentTarget) return;
    const box = e.currentTarget.getBoundingClientRect();
    if (e.clientX < box.left || e.clientX > box.right || e.clientY < box.top || e.clientY > box.bottom) {
      if (name === "#panel") closePanel();
      else e.currentTarget.close();
    }
  });
document.addEventListener(
  "error",
  (e) => {
    if (e.target.tagName === "IMG") {
      const missing = document.createElement("span");
      missing.className = "missing";
      missing.textContent = "图片文件缺失";
      e.target.replaceWith(missing);
    }
  },
  true
);
if (!desktop) {
  indexes();
  paint();
}
