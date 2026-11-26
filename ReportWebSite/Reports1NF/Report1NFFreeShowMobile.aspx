<%@ Page Language="C#" AutoEventWireup="true" CodeFile="Report1NFFreeShowMobile.aspx.cs" Inherits="Reports1NF_Report1NFFreeShowMobile" %>
<%@ Reference Page="~/Reports1NF/Report1NFFreeShow.aspx" %>
<!doctype html>
<html lang="uk">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Вільні приміщення</title>
<style>
:root{--blue:#0b5cad;--blue-d:#08467f;--bg:#f2f4f7;--card:#fff;--text:#1d2533;--muted:#667085;--line:#e4e7ec;--green:#0f8a4b;--amber:#b25e09;--r:12px}
*{box-sizing:border-box}
body{margin:0;background:#d0d5dd;font:15px/1.4 system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;color:var(--text)}
.phone{max-width:420px;min-height:100vh;margin:0 auto;background:var(--bg);position:relative}
header{position:sticky;top:0;z-index:5;background:var(--blue);color:#fff;padding:10px 12px 12px}
.bar{display:flex;align-items:center;gap:8px}
.bar h1{flex:1;font-size:17px;margin:0;font-weight:600}
.ibtn{background:none;border:0;color:inherit;min-width:44px;min-height:44px;font-size:20px;border-radius:8px;cursor:pointer}
.ibtn:active{background:rgba(255,255,255,.15)}
.search{display:flex;gap:8px;margin-top:8px}
.search input{flex:1;min-width:0;height:44px;border:0;border-radius:10px;padding:0 12px;font-size:16px}
.fbtn{height:44px;padding:0 14px;border:0;border-radius:10px;background:#fff;color:var(--blue);font-weight:600;font-size:15px;position:relative}
.fbtn b{position:absolute;top:-6px;right:-6px;background:#d92d20;color:#fff;border-radius:10px;font-size:11px;padding:1px 6px}
[hidden]{display:none!important}
.overlay-open{overflow:hidden}
.summary{gap:8px;flex-wrap:wrap;padding:10px 14px;color:var(--muted);font-size:13px;display:flex;justify-content:space-between}
.list{padding:0 10px 16px;display:flex;flex-direction:column;gap:10px}
.card{background:var(--card);border-radius:var(--r);padding:12px 14px;box-shadow:0 1px 2px rgba(16,24,40,.08);cursor:pointer}
.card .top{display:flex;justify-content:space-between;gap:8px;align-items:flex-start}
.card .top>div:first-child{min-width:0}
.addr{overflow-wrap:anywhere;font-weight:600;font-size:16px}
.area{white-space:nowrap;font-weight:700;color:var(--blue-d);font-size:16px}
.area small{font-weight:400;color:var(--muted);font-size:12px}
.meta{overflow-wrap:anywhere;color:var(--muted);font-size:13px;margin-top:2px}
.status{display:inline-block;margin-top:8px;font-size:12px;padding:3px 8px;border-radius:20px;background:#e7f6ee;color:var(--green)}
.status.prep{background:#fef3e2;color:var(--amber)}
.holder{margin-top:6px;font-size:13px;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
.acts{display:flex;gap:8px;margin-top:10px}
.acts button,.acts a{flex:1;min-height:40px;border:1px solid var(--line);background:#fff;border-radius:10px;font-size:13px;color:var(--text);text-decoration:none;display:flex;align-items:center;justify-content:center;gap:4px}
.acts .primary{background:var(--blue);border-color:var(--blue);color:#fff;font-weight:600}
.more{margin:4px 10px 24px;width:calc(100% - 20px);height:48px;border:1px solid var(--blue);color:var(--blue);background:#fff;border-radius:10px;font-size:15px;font-weight:600}
/* detail */
.detail,.shade,.sheet{position:fixed;left:0;right:0;margin:0 auto;max-width:420px}
.detail{top:0;bottom:0;background:var(--bg);z-index:10;overflow-y:auto;display:none}
.detail.open{display:block}
.sec{background:#fff;margin:10px;border-radius:var(--r);padding:4px 14px}
.sec h3{font-size:12px;text-transform:uppercase;letter-spacing:.04em;color:var(--muted);margin:10px 0 4px}
.row{display:flex;justify-content:space-between;gap:12px;padding:9px 0;border-top:1px solid var(--line);font-size:14px}
.row:first-of-type{border-top:0}
.row span:first-child{color:var(--muted);flex:0 0 45%}
.row span:last-child{text-align:right;word-break:break-word}
.sticky{position:sticky;bottom:0;padding:10px;background:linear-gradient(transparent,var(--bg) 30%);display:flex;gap:8px}
.sticky button,.sticky a{flex:1;height:48px;border-radius:10px;border:1px solid var(--blue);background:#fff;color:var(--blue);font-weight:600;font-size:15px;display:flex;align-items:center;justify-content:center;text-decoration:none}
.sticky .primary{background:var(--blue);color:#fff}
/* filter sheet */
.shade{top:0;bottom:0;background:rgba(0,0,0,.4);z-index:20}
.sheet{bottom:0;background:#fff;border-radius:16px 16px 0 0;z-index:21;max-height:85%;overflow-y:auto;padding:8px 16px 0}
.grab{width:40px;height:4px;border-radius:2px;background:var(--line);margin:4px auto 10px}
.sheet h2{font-size:18px;margin:0 0 8px}
label{display:block;font-size:13px;color:var(--muted);margin:12px 0 4px}
select,.sheet input{width:100%;height:44px;border:1px solid var(--line);border-radius:10px;padding:0 10px;font-size:16px;background:#fff}
.two{display:flex;gap:8px}
.empty{text-align:center;color:var(--muted);padding:40px 20px}
.acts>*{min-width:0;padding:4px;line-height:1.2;text-align:center}
.account{margin-left:auto;max-width:45%;text-align:right}
.account a{display:block;color:inherit;padding:8px 4px;overflow-wrap:anywhere}
.account summary{cursor:pointer;padding:8px 4px}
.gallery{top:0;bottom:0;z-index:30;position:fixed;left:0;right:0;max-width:420px;margin:auto;
  display:flex;flex-direction:column;background:#17202d;color:#fff;overflow:auto}
.gallery figure{flex:1;min-height:160px;display:grid;place-items:center;margin:0;padding:8px}
.gallery img{display:block;max-width:100%;max-height:72vh;object-fit:contain}
.gallery nav{display:flex;justify-content:center;align-items:center;gap:12px;padding:12px}
.gallery nav button{min-width:44px;min-height:44px}
.gallery a{color:#fff;text-align:center;padding:12px}
.feedback{margin:0;padding:8px 14px}
</style>
</head>
<body data-application-token="<%= Server.HtmlEncode(ApplicationToken) %>"
      data-login-url="<%= Server.HtmlEncode(LoginUrl) %>">
<div class="phone">
  <header>
    <div class="bar">
      <h1>Вільні приміщення</h1>
      <% if (HasCabinet) { %>
      <details class="account">
        <summary aria-label="Меню користувача">☰</summary>
        <% if (Request.IsAuthenticated) { %>
        <a href="<%= Server.HtmlEncode(AccountUrl) %>">Вийти (<%: User.Identity.Name %>)</a>
        <% } else { %>
        <a href="<%= Server.HtmlEncode(LoginUrl) %>">Увійти</a>
        <% } %>
      </details>
      <% } %>
    </div>
    <div class="search">
      <input id="q" type="search" maxlength="200" placeholder="Вулиця, балансоутримувач, ЄДРПОУ…" aria-label="Пошук">
      <button class="fbtn" id="openF">Фільтри<b id="fcount" hidden></b></button>
    </div>
  </header>

  <div class="summary" aria-live="polite"><span id="cnt"></span><span id="sum"></span></div>
  <p id="applicationFeedback" class="feedback" role="status" hidden></p>
  <p class="empty" id="loadError" role="alert" hidden>Не вдалося завантажити дані. <button type="button" id="retry">Повторити</button></p>
  <div class="list" id="list"></div>
  <button class="more" id="more" hidden></button>

  <!-- картка об'єкта -->
  <section class="detail" id="detail" aria-label="Картка об'єкта"></section>

  <section class="gallery" id="gallery" role="dialog" aria-modal="true" aria-label="Фото" hidden>
    <header class="bar"><button type="button" class="ibtn" id="closeGallery" aria-label="Назад">←</button><h1>Фото</h1></header>
    <figure><img id="galleryImage" alt="" hidden><p id="photoMessage" role="status"></p></figure>
    <nav aria-label="Гортання фото" id="photoNav" hidden>
      <button type="button" id="prevPhoto" aria-label="Попереднє фото">←</button>
      <span id="photoCount" aria-live="polite"></span>
      <button type="button" id="nextPhoto" aria-label="Наступне фото">→</button>
    </nav>
    <a id="downloadPhotos">Завантажити фото та плани</a>
  </section>

  <!-- фільтри -->
  <div class="shade" id="shade" hidden></div>
  <div class="sheet" id="sheet" hidden role="dialog" aria-label="Фільтри">
    <div class="grab"></div>
    <h2>Фільтри</h2>
    <label>Загальна площа, м²</label>
    <div class="two"><input id="fMin" type="number" min="0" step="any" inputmode="decimal" placeholder="від" aria-label="Площа від"><input id="fMax" type="number" min="0" step="any" inputmode="decimal" placeholder="до" aria-label="Площа до"></div>
    <label for="fDist">Район</label>
    <select id="fDist"><option value="">Усі райони</option></select>
    <label for="fStreet">Вулиця</label>
    <input id="fStreet" list="streets" maxlength="200" placeholder="Почніть вводити назву" autocomplete="off">
    <datalist id="streets"></datalist>
    <p id="filterError" role="alert" hidden>Вкажіть невід’ємну площу. Значення «від» має бути не більшим за «до».</p>
    <div class="sticky">
      <button id="resetF">Скинути</button>
      <button class="primary" id="applyF">Показати</button>
    </div>
  </div>
</div>

<script src="../Scripts/Report1NFFreeShowMobile.js" defer></script>
</body>
</html>
