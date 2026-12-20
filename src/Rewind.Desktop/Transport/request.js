(async function fetchMyPage(job, extract) {
  "use strict";
  const fail = (status) => ({ status });
  if (location.origin !== "https://user.qzone.qq.com") return fail("login");
  const api = window.QZONE?.FP || window.QZONE?.FrontPage;
  const current = () =>
    String(window.g_iLoginUin || api?.getLoginUin?.() || window.g_userProfile?.loginUin || "").replace(
      /^o0*/,
      ""
    );
  const account = current();
  if (!/^[1-9]\d{4,11}$/.test(account)) return fail("login");
  if (job.channel === "verify") return { status: "ok", account };
  if (account !== job.account) return fail("account");
  const { offset, count, before, channel } = job;
  const routes = {
    posts: [
      "taotao.qq.com/cgi-bin/emotion_cgi_msglist_v6",
      {
        pos: offset,
        num: count,
        ftype: 0,
        sort: 0,
        replynum: 0,
        callback: "_preloadCallback",
        code_version: 1
      }
    ],
    feed: [
      "ic2.qzone.qq.com/cgi-bin/feeds/feeds2_html_pav_all",
      {
        offset,
        count,
        begin_time: 0,
        end_time: before,
        getappnotification: 1,
        getnotifi: 1,
        has_get_key: 0,
        set: 0,
        useutf8: 1,
        outputhtmlfeed: 1,
        scope: 1
      }
    ],
    board: [
      "m.qzone.qq.com/cgi-bin/new/get_msgb",
      {
        hostUin: account,
        num: count,
        start: offset,
        hostword: 0,
        essence: 1,
        iNotice: 0,
        inCharset: "utf-8",
        outCharset: "utf-8",
        ref: "qzone"
      }
    ]
  };
  if (!Object.hasOwn(routes, channel)) return fail("format");
  const [path, parameters] = routes[channel];
  const url = new URL("/proxy/domain/" + path, location.origin);
  try {
    const token =
      typeof api?.getACSRFToken === "function"
        ? api.getACSRFToken(url.href)
        : window.QZFL?.pluginsDefine?.getACSRFToken?.(url.href);
    if (!token) return fail("unsupported");
    url.search = new URLSearchParams({ ...parameters, uin: account, format: "jsonp", g_tk: String(token) });
    const result = await fetch(url.href, {
      credentials: "same-origin",
      mode: "same-origin",
      redirect: "error",
      cache: "no-store",
      signal: AbortSignal.timeout(18000)
    });
    if (!result.ok) return fail("refused");
    if (Number(result.headers.get("content-length")) > 10000000) return fail("large");
    const raw = await result.text();
    if (current() !== account) return fail("account");
    return { status: "ok", account, ...extract(raw, channel, offset) };
  } catch (err) {
    if (err.name === "SyntaxError") return fail("format");
    return fail(["large", "refused", "format"].includes(err.message) ? err.message : "network");
  }
});
