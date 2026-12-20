const host = window.chrome?.webview;
function send(type, detail = {}) {
  if (demo) return;
  if (!host) {
    toast("请从空间拾光桌面端打开此页面。", true);
    return;
  }
  host.postMessage({ type, ...detail });
}
function sample() {
  const examples = [
    ["clue", "2016-08-26 18:32", "海风把明信片吹跑了，最后还是追了回来。", "alias", [0], "小岛来信"],
    [
      "clue",
      "2016-06-15 16:47",
      "放学铃响的时候，操场的影子刚好越过第三条跑道。",
      "alias",
      [1],
      "小岛来信"
    ],
    ["clue", "2015-11-02 21:11", "周末见。记得带相机！", "unknown", [], ""],
    ["clue", "2014-02-03 08:49", "今天起得好早，湖面上的第一艘小船。", "alias", [2], "小岛来信"],
    ["clue", "2013-10-17 12:05", "转发 · 这个夏天过得好快。", "forward", [], ""],
    ["clue", "2013-08-07 19:14", "纸飞机 ：明天校门口见。", "other", [], "纸飞机"],
    ["post", "2015-07-19 17:21", "去看海，看一整天。", "mine", [0], "我的原帖"],
    ["fragment", "2013-01-05 14:08", "", "unknown", [1], ""],
    ["board", "2012-12-31 23:57", "新的一年也要常联系。", "message", [], "纸飞机"]
  ];
  const rows = [],
    cards = [];
  for (const [type, date, body, attribution, pictures, title] of examples) {
    const evidence = [];
    const count = type === "clue" && attribution === "alias" ? 3 : 1;
    for (let n = 0; n < count; n++) {
      evidence.push(rows.length);
      const kind = type === "board" ? "留言" : type === "post" ? "原帖" : n === 1 ? "评论" : "点赞";
      rows.push({
        kind,
        actor: ["纸飞机", "山野", "小满"][n],
        date,
        body: attribution === "alias" ? title + " ：" + body : body,
        pictures,
        source: "示例档案",
        rawDate: "",
        action: ""
      });
    }
    cards.push({
      type,
      date,
      last: date,
      body,
      attribution,
      title,
      pictures,
      evidence,
      reason: attribution === "alias" ? "摘录开头与曾用昵称一致，仍需本人核对。" : "虚构的示例记录。",
      join: count > 1 ? "文字和配图一致" : ""
    });
  }
  return {
    account: "示例 · 不读本机文件",
    aliases: ["小岛来信"],
    cards,
    rows,
    photos: ["shore", "school", "lake"].map((file) => ({ state: "art", file, width: 640, height: 400 })),
    stats: { files: 3, available: 3, links: 3, clues: 6, originals: 1, fragments: 1, messages: 1 }
  };
}
function aliasesInput() {
  return `<label class="field">曾用昵称 <span>可选，每行一个</span>
    <textarea rows="3" maxlength="4000" id="aliases" placeholder="填写以前用过的空间昵称">${escapeText(book.aliases.join("\n"))}</textarea></label>`;
}
function editAliases(imported = false) {
  dialog(
    panelTitle(imported ? "旧档案已导入" : "核对曾用昵称", "昵称只用来排列和标记线索，不能单独证明作者。") +
      aliasesInput() +
      `<div class="dialog-actions">${btn("close", imported ? "先看看" : "取消", "", "text")}${btn("save-aliases", "清洗并重建", "check", "primary")}</div>`
  );
}
const names = { posts: "说说原帖", feed: "历史互动", board: "留言板" };
function setup() {
  const progress = app.progress || {};
  const resumable = Object.values(progress).some((p) => !p.complete && p.pages);
  const done = Object.values(progress).some((p) => p.complete);
  const date = progress.feed?.before
    ? new Date((progress.feed.before + 28800) * 1000).toISOString().slice(0, 10)
    : "";
  const checklist = Object.entries(names)
    .map(([k, n]) => {
      const p = progress[k];
      return `<label class="task"><input name="channels" value="${k}" type="checkbox" ${k !== "board" || (p && !p.complete) ? "checked" : ""}>
      <strong>${n}</strong><span>${
        p
          ? `${p.complete ? "上次完成" : "可继续"} · ${fmt(p.offset)} 条`
          : { posts: "核对现有原帖", feed: "寻找旧说说的线索", board: "单独归档，可能较慢" }[k]
      }</span></label>`;
    })
    .join("");
  dialog(
    panelTitle("抓取我的空间", `已登录 ${app.account}。每页单独保存，随时可以暂停。`) +
      `<p class="why"><strong>免责声明</strong>　${escapeText(disclaimer)}</p>
    <div class="tasks">${checklist}</div>
    <label class="task"><input id="get-pictures" type="checkbox" checked><strong>缓存照片</strong><span>仅请求腾讯图床，保留本地副本</span></label>
    ${aliasesInput()}
    <details ${date || resumable || done ? "open" : ""}><summary>进度和时间范围</summary>
      <label class="field">互动截止日 <span>可留空，服务可能忽略此日期</span><input id="before" type="date" min="2005-01-01" value="${date}"></label>
      <label class="check"><input id="restart" type="checkbox" ${done && !resumable ? "checked" : ""}>从头检查所选来源，保留已抓到的内容</label>
      <p class="soft">不勾选时从上次保存的位置继续，已完成的来源会跳过。修改日期后需从头检查。</p>
    </details>
    <div class="dialog-actions">${btn("close", "取消", "", "text")}${btn("start", "开始抓取与重建", "cloud", "primary")}</div>`
  );
}
function cacheDialog() {
  const s = book.stats;
  dialog(
    panelTitle(
      "本地照片",
      `${fmt(s.files)} 份不同文件，覆盖 ${fmt(s.available)} / ${fmt(s.links)} 个地址。`
    ) +
      `<div class="prose"><h3>从原始图片地址缓存</h3>
    <p>会将存档中的原始路径和参数通过 HTTPS 发给对应的腾讯图片服务器。图片请求不带登录 Cookie，不会把档案上传到其他服务。</p>
    <label class="check"><input type="checkbox" id="retry">同时重试此前失效的图片地址</label>
    <p>部分旧链接已过期。可先登录并从头检查原帖与互动，再缓存新取得的地址。</p>
    ${btn("download", "开始缓存", "cloud", "primary")}
    <hr><h3>接入已有的本地缓存</h3><p>选择含“图片清单.json”和“程序数据”的旧照片文件夹，同时导入配套的早期留言补录。</p>
    ${btn("attach", "选择本地照片文件夹", "import")}</div>`
  );
}
function settings() {
  const profiles = app.sessions || [];
  const options = profiles
    .map(
      (id, i) =>
        `<option value="${i}" ${i === app.active ? "selected" : ""}>${escapeText(id)} · 档案 ${i + 1}</option>`
    )
    .join("");
  dialog(
    panelTitle("账号与设置", "Qzone Rewind · __APP_VERSION__ · MIT License") +
      `<div class="prose">
      <h3>${app.online ? "已登录 " + escapeText(app.account) : "登录状态"}</h3>
      <p>由独立的 WebView2 配置保存登录状态。清除登录不会删除已保存的本机档案。</p>
      <div class="actions">${btn("login", "扫码登录", "scan", "primary")}${btn("logout", "清除本机登录")}</div>
      ${profiles.length ? `<hr><h3>切换本机档案</h3><div class="actions"><select id="account" aria-label="本机账号">${options}</select>${btn("switch", "打开")}</div>` : ""}
      ${book ? `<hr><h3>档案管理</h3><div class="actions">${btn("aliases", "曾用昵称", "person")}${btn("cache", "本地照片", "photo")}${btn("import", "导入旧档案", "import")}</div>` : ""}
      <hr><p>默认存放在当前 Windows 用户的本地应用数据目录 QzoneRewind 下。档案文件包含个人资料，请保护好系统账户和备份。</p>
    </div>`
  );
}
function studio(action, target) {
  if (action === "leave") {
    demo = false;
    book = app.book;
    indexes();
    jump();
    return;
  }
  if (action === "example") {
    demo = true;
    book = sample();
    indexes();
    jump();
    return;
  }
  if (demo) return;
  switch (action) {
    case "settings":
      return settings();
    case "aliases":
      return editAliases();
    case "capture":
      return setup();
    case "cache":
      return cacheDialog();
    case "login":
    case "attach":
    case "logout":
      if ($("#panel").open) closePanel();
      send(action);
      return;
    case "import":
      dialog(
        panelTitle("导入旧档案", "打开原始导出文件，不会修改源文件。") +
          `<div class="prose"><p>选择以 <b>_export.json</b> 结尾的文件，或旧版 <b>_view.html</b> 网页。同一目录下按账号命名的互动文件会自动一并读取。</p>
        <p>如有照片缓存，可在导入后进入“照片 → 缓存图片”接入已有文件。</p>
        <div class="dialog-actions">${btn("close", "取消", "", "text")}${btn("pick", "选择文件", "import", "primary")}</div></div>`
      );
      return;
    case "pick":
      closePanel();
      send("import");
      return;
    case "export":
      dialog(
        panelTitle("导出离线档案", "保存在新文件夹中，包含可以直接打开的网页。") +
          `<div class="prose"><p>将导出所有分类、互动者、核对备注和缓存的照片。不会复制登录状态与图片请求清单。</p>
         <p>档案未加密。转移或备份时，请连同图片子目录一起妥善保管。</p>
         <div class="dialog-actions">${btn("close", "取消", "", "text")}${btn("save", "选择目录并导出", "export", "primary")}</div></div>`
      );
      return;
    case "save":
      closePanel();
      send("export");
      return;
    case "switch": {
      const index = Number($("#account").value);
      closePanel();
      send("switch", { index });
      return;
    }
    case "review": {
      const params = { key: opened.key, mark: target.dataset.mark, note: $("#note").value };
      closePanel();
      send("review", params);
      return;
    }
    case "save-aliases": {
      const aliases = $("#aliases").value;
      closePanel();
      send("aliases", { aliases });
      return;
    }
    case "download": {
      const retry = $("#retry").checked;
      closePanel();
      send("cache", { retry });
      return;
    }
    case "start": {
      const channels = Array.from(document.querySelectorAll("[name=channels]:checked"), (x) => x.value);
      if (!channels.length) {
        document.querySelector("[name=channels]").focus();
        return;
      }
      const p = {
        channels,
        photos: $("#get-pictures").checked,
        aliases: $("#aliases").value,
        before: $("#before").value,
        restart: $("#restart").checked
      };
      closePanel();
      send("capture", p);
      return;
    }
    case "pause":
      target.disabled = true;
      target.textContent = "正在暂停…";
      send("pause");
      return;
  }
}
function receive(msg) {
  const busy = $("#busy");
  switch (msg.type) {
    case "state": {
      const reset = app.active !== msg.active || !book;
      app = msg;
      if (demo) break;
      book = app.book;
      indexes();
      if (reset) jump();
      else paint();
      break;
    }
    case "signed":
      busy.close();
      jump();
      setup();
      break;
    case "imported":
      busy.close();
      jump();
      editAliases(true);
      break;
    case "progress":
      busy.innerHTML =
        `<div class="spinner"></div><h2>${escapeText(msg.title)}</h2><p>${escapeText(msg.detail)}</p>` +
        (msg.pausable ? btn("pause", "暂停并保留进度") : "");
      if (!busy.open) busy.showModal();
      break;
    case "done":
      busy.close();
      if (msg.error && $("#panel").open) closePanel();
      if (msg.message && !$("#panel").open) toast(msg.message, msg.error);
      break;
    case "exported":
      busy.close();
      dialog(
        panelTitle("离线档案已保存") +
          `<div class="prose"><p>在以下文件夹双击“打开档案.html”即可阅读。</p><p class="path">${escapeText(msg.path)}</p></div>`
      );
      break;
  }
}
$("#busy").addEventListener("cancel", (e) => e.preventDefault());
host?.addEventListener("message", (e) => receive(e.data));
if (host) send("ready");
else welcome();
