// This function runs inside the official Qzone page. The only result is a typed
// page of data. No executable part of a JSONP response is ever evaluated.
(function readQzonePage() {
  "use strict";
  const text = (s, max = 50000) =>
    String(s ?? "")
      .slice(0, max)
      .trim();
  const digits = (x) =>
    String(x ?? "")
      .replace(/^o0*/, "")
      .match(/^[1-9]\d{4,11}$/)?.[0] || "";
  const id = (x) => text(x, 200).match(/^[\w.-]{1,180}$/)?.[0] || "";
  const fragment = (html) => {
    const template = document.createElement("template");
    template.innerHTML = String(html || "");
    const part = template.content;
    part.querySelectorAll("style,script,noscript").forEach((el) => el.remove());
    part.querySelectorAll("br").forEach((el) => el.replaceWith(document.createTextNode("\n")));
    part
      .querySelectorAll("img[alt]")
      .forEach((el) => el.after(document.createTextNode(el.getAttribute("alt"))));
    return part;
  };
  const simple = (s) =>
    text(s)
      .replace(/\\[nrt]/g, " ")
      .replace(/\s+/g, " ")
      .trim();
  const attr = (el, key) => el?.getAttribute(key) || "";
  const links = (list) =>
    [
      ...new Set(
        list
          .map((url) => text(url, 4097).replaceAll("&amp;", "&"))
          .filter((url) => /^(?:https?:)?\/\//i.test(url) && url.length <= 4096)
      )
    ].slice(0, 120);

  function fields(html) {
    return text(fragment(html).textContent);
  }

  function visible(row) {
    const urls = [];
    for (const pic of Array.isArray(row.pic) ? row.pic : []) {
      const values = [pic.url3, pic.url2, pic.url1, pic.url, pic.smallurl].filter(Boolean);
      urls.push(...values);
    }
    const target = id(row.tid);
    if (!target) throw new Error("format");
    return {
      kind: "post",
      id: target,
      postId: target,
      actorId: digits(row.uin),
      actor: text(row.name, 160),
      content: text(row.content),
      stamp: text(row.created_time),
      time: text(row.createTime, 160),
      images: links(urls)
    };
  }

  function board(row) {
    return {
      kind: "board",
      id: id(row.id),
      actorId: digits(row.uin ?? row.qq),
      actor: text(row.nickname, 160),
      content: text(row.ubbContent || fields(row.htmlContent)),
      stamp: text(row.pubtime),
      time: text(row.pubtime, 160),
      images: []
    };
  }

  function readObject(raw, channel, offset) {
    const start = raw.indexOf("{"),
      end = raw.lastIndexOf("}");
    if (start === -1 || end <= start) throw new Error("format");
    const obj = JSON.parse(raw.slice(start, end + 1));
    if (obj.code != null && Number(obj.code) !== 0) throw new Error("refused");
    const posts = channel === "posts";
    const total = Number((posts ? obj.total : obj.data?.total) ?? -1);
    const list = posts ? obj.msglist : obj.data?.commentList;
    if (list == null && total >= 0 && offset >= total) return { items: [], total, more: false };
    if (!Array.isArray(list) || list.length > 1000) throw new Error("format");
    return {
      items: list.map(posts ? visible : board),
      total: Number.isSafeInteger(total) ? total : -1,
      more: total >= 0 ? offset + list.length < total : list.length === 0 ? false : null
    };
  }

  function readFeed(raw) {
    const decoded = raw.replace(
      /\\(?:x([\da-f]{2})|u([\da-f]{4})|(["'/\\])|([nrt]))/gi,
      (_, hex, unit, literal, blank) =>
        literal || (blank ? " " : String.fromCharCode(parseInt(hex || unit, 16)))
    );
    const total = Number(raw.match(/["']?\btotal_number["']?\s*:\s*["']?(\d+)/i)?.[1] ?? -1);
    const has = raw.match(/["']?\bhasMoreFeeds["']?\s*:\s*["']?(true|false|1|0)/i)?.[1];
    const more = has == null ? null : /^(true|1)$/i.test(has);
    const starts = [
      ...decoded.matchAll(/<li\b[^>]{0,1500}\bclass\s*=\s*["'][^"']*\bf-single\b[^"']*["'][^>]*>/gi)
    ];
    if (starts.length > 1000) throw new Error("format");
    if (!starts.length && !(more === false || total === 0)) throw new Error("format");
    const items = starts.map((match, i) => {
      const html = decoded.slice(match.index, starts[i + 1]?.index ?? decoded.length);
      if (html.length > 600000) throw new Error("format");
      const li = fragment(html).querySelector("li.f-single");
      if (!li) throw new Error("format");
      const who = li.querySelector("a.f-name, a.q_namecard, .f-nick a");
      const actorId =
        digits(attr(who, "link").replace(/^nameCard_/, "")) ||
        digits(attr(who, "data-uin")) ||
        digits(attr(who, "uin"));
      const label = simple(
        [...li.querySelectorAll("span.state,.f-action .action")].map((s) => s.textContent).join(" ")
      ).slice(0, 200);
      const action = label || simple(li.querySelector(".f-single-head,.f-head")?.textContent).slice(0, 200);
      const kind = /留言|留言板/.test(action)
        ? "board"
        : /转发|转播|转载/.test(action)
          ? "forward"
          : /评论|回复/.test(action)
            ? "comment"
            : /点赞|赞了|赞过|觉得很赞|赞同|^赞$/.test(action)
              ? "like"
              : /访问|浏览|看了/.test(action)
                ? "visit"
                : "other";
      const info = li.querySelector("div.info-detail,.f-info .time,.f-time");
      const title =
        li.querySelector("p.txt-box-title") ||
        li.querySelector("div.f-info") ||
        li.querySelector(".txt-box .txt-box-content,.f-single-content .f-content");
      const content = text(title?.textContent);
      const imgs = [...li.querySelectorAll("img")].filter(
        (node) => !node.closest(".avatar,.f-avatar,.f-single-head,.f-userface,.user-avatar,.f-reply")
      );
      const images = links(
        imgs.flatMap((el) =>
          ["data-src", "data-original", "orgsrc", "src", "data-url"].map((k) => attr(el, k))
        )
      );
      // The actor of a like is not the author. Never derive an original ID from a feed element ID.
      return {
        kind,
        action,
        actor: simple(who?.textContent).slice(0, 160),
        actorId,
        content,
        images,
        id: id(attr(li, "data-feedid") || attr(li, "feedid")),
        postId: id(attr(li, "data-post-tid") || attr(title, "data-post-tid")),
        stamp: text(attr(li, "abstime") || attr(li.querySelector("[abstime]"), "abstime"), 100),
        time: simple(info?.textContent).slice(0, 180)
      };
    });
    if (items.length && items.every((r) => !r.time && !r.stamp && !r.actorId && !r.action))
      throw new Error("format");
    return { items, more, total };
  }

  return function extract(raw, channel, offset) {
    if (raw.length > 10000000) throw new Error("large");
    if (
      /waf\.tencent\.com|need login|登录超时|未登录|访问过于频繁|访问受限|请先登录/i.test(
        raw.slice(0, 1200)
      )
    )
      throw new Error("refused");
    const code = raw.match(/(?:^|[\s{,])["']?code["']?\s*:\s*["']?(-?\d+)/i);
    if (code && Number(code[1]) !== 0) throw new Error("refused");
    if (channel === "feed") return readFeed(raw);
    if (channel === "posts" || channel === "board") return readObject(raw, channel, offset);
    throw new Error("format");
  };
})();
