(() => {
    "use strict";

    const $ = id => document.getElementById(id);
    const emptyFilters = () => ({ min: null, max: null, district: "", street: "" });
    const formatter = new Intl.NumberFormat("uk-UA", {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });
    const number = value => value == null ? "—" : formatter.format(value);
    const escape = value => String(value == null || value === "" ? "—" : value)
        .replace(/[&<>"]/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[character]);

    let filters = emptyFilters();
    let rows = [];
    let hasOptions = false;
    let requestVersion = 0;
    let searchTimer;
    let retryAppend = false;
    let detailTrigger;
    let detailObject;
    let firstLoad = true;
    let galleryObject;
    let galleryTrigger;
    let photoIds = [];
    let photoIndex = 0;
    let galleryRequest = 0;
    const pendingApplications = new Set();

    function actions(object, inDetail) {
        const disabled = !object.photo ? " disabled" : "";
        const photo = `<button type="button" data-action="photo"${disabled}>📷 Фото</button>`;
        const details = inDetail ? "" : '<button type="button" data-action="details">Деталі →</button>';
        let rental = "";
        if (object.canApply) {
            const submitting = pendingApplications.has(object.id) ? " disabled" : "";
            rental = `<button type="button" class="primary" data-action="apply"${submitting}>Подати заявку</button>`;
        } else if (object.auction) {
            rental = `<a href="https://prozorro.sale/auction/${encodeURIComponent(object.auction)}" target="_blank" rel="noopener">Аукціон ↗</a>`;
        }
        return `<div class="acts${inDetail ? " sticky" : ""}">${photo}${details}${rental}</div>`;
    }

    function card(object, index) {
        return `<article class="card" data-index="${index}">
            <div class="top">
                <div><div class="addr">${escape(object.street)}, ${escape(object.house)}</div>
                <div class="meta">${escape(object.dist)} р-н · № ${object.id}${object.descr ? " · " + escape(object.descr) : ""}</div></div>
                <div class="area">${number(object.total)}<small> м²</small></div>
            </div>
            <span class="status ${object.status.startsWith("Підготов") ? "prep" : ""}">${escape(object.status)}</span>
            <div class="holder">${escape(object.holder)}</div>
            ${object.applied ? '<div class="meta">Заявка подана</div>' : ""}
            ${actions(object, false)}
        </article>`;
    }

    async function request(method, body) {
        const response = await fetch("Report1NFFreeShowMobile.aspx/" + method + window.location.search, {
            method: "POST",
            headers: { "Content-Type": "application/json; charset=utf-8" },
            body: JSON.stringify(body)
        });
        if (!response.ok) throw new Error("Report request failed");
        return (await response.json()).d;
    }

    async function load(append = false) {
        const version = ++requestVersion;
        const offset = append ? rows.length : 0;
        $("loadError").hidden = true;
        $("more").disabled = true;
        $("list").setAttribute("aria-busy", "true");
        if (!append) {
            rows = [];
            $("list").replaceChildren();
            $("cnt").textContent = "Завантаження…";
            $("sum").textContent = "";
            $("more").hidden = true;
        }
        try {
            const result = await request("ReadObjects", {
                ...filters, query: $("q").value.trim(), offset, includeOptions: !hasOptions
            });
            if (version !== requestVersion) return;
            if (!hasOptions) {
                result.districts.forEach(value => $("fDist").add(new Option(value, value)));
                result.streets.forEach(value => $("streets").append(new Option(value, value)));
                hasOptions = true;
            }
            rows.push(...result.rows);
            $("list").insertAdjacentHTML("beforeend", result.rows.map((object, index) => card(object, offset + index)).join(""));
            if (!rows.length) {
                $("list").innerHTML = '<div class="empty">Нічого не знайдено.<br>Змініть пошук або фільтри.</div>';
            }
            $("cnt").textContent = `Показано ${rows.length} з ${result.total}`;
            $("sum").textContent = `Σ ${number(result.area)} м²`;
            $("more").hidden = rows.length >= result.total || !result.rows.length;
            $("more").textContent = `Показати ще ${Math.min(25, result.total - rows.length)}`;
            if (firstLoad && result.selectedId != null && rows.length === 1) {
                detailTrigger = $("list").querySelector('[data-action="details"]');
                showDetails(rows[0]);
            }
            firstLoad = false;
        } catch (error) {
            if (version !== requestVersion) return;
            retryAppend = append;
            if (!append) $("cnt").textContent = "";
            $("loadError").hidden = false;
        } finally {
            if (version === requestVersion) {
                $("more").disabled = false;
                $("list").removeAttribute("aria-busy");
            }
        }
    }

    function showDetails(object) {
        detailObject = object;
        const row = (name, value) => `<div class="row"><span>${name}</span><span>${value}</span></div>`;
        $("detail").innerHTML = `
            <header><div class="bar"><button type="button" class="ibtn" id="back" aria-label="Назад">←</button><h1>Об’єкт № ${object.id}</h1></div></header>
            <div class="sec"><h3>Адреса</h3>${row("Район", escape(object.dist))}${row("Вулиця", escape(object.street))}
                ${row("Будинок", escape(object.house))}</div>
            <div class="sec"><h3>Приміщення</h3>${row("Характеристика", escape(object.descr))}
                ${row("Загальна площа", number(object.total) + " м²")}${row("Корисна площа", number(object.useful) + " м²")}
                ${row("Технічний стан", escape(object.tech))}${row("Можливе використання", escape(object.use))}
                ${row("Тип об’єкта", escape(object.type))}${row("Пам’ятка культурної спадщини", escape(object.monument))}</div>
            <div class="sec"><h3>Комунікації</h3>${row("Водопостачання", escape(object.water))}
                ${row("Теплопостачання", escape(object.heat))}${row("Потужність електромережі", escape(object.power))}
                ${row("Газопостачання", escape(object.gas))}</div>
            <div class="sec"><h3>Передача в оренду</h3>${row("Стан процесу", escape(object.status))}
                ${row("Включено до переліку №", escape(object.list))}${row("Код у ЕТС Прозорро", escape(object.auction))}
                ${row("Особа для ознайомлення", escape(object.contact))}
                ${object.applied ? row("Заявка", "Подана") : ""}</div>
            <div class="sec"><h3>Балансоутримувач</h3>${row("Назва", escape(object.holder))}
                ${row("Код ЄДРПОУ", escape(object.edrpou))}${row("Орендодавець", escape(object.lessor))}</div>
            <p class="feedback" id="detailFeedback" role="status" hidden></p>
            ${actions(object, true)}`;
        $("detail").classList.add("open");
        $("detail").scrollTop = 0;
        document.body.classList.add("overlay-open");
        $("back").addEventListener("click", closeDetails);
        $("detail").querySelector(".acts").addEventListener("click", event => handleAction(event, object));
        $("back").focus();
    }

    function closeDetails() {
        $("detail").classList.remove("open");
        detailObject = null;
        document.body.classList.remove("overlay-open");
        if (detailTrigger?.isConnected) detailTrigger.focus();
        else $("q").focus();
    }

    function handleAction(event, object) {
        const button = event.target.closest("button[data-action]");
        if (!button || button.dataset.action === "details") return false;
        if (button.disabled) return true;
        if (button.dataset.action === "photo") openGallery(object, button);
        if (button.dataset.action === "apply") submitApplication(object, button);
        return true;
    }

    async function submitApplication(object, button) {
        if (!object.canApply || pendingApplications.has(object.id)) return;
        const { applicationToken, loginUrl } = document.body.dataset;
        if (!applicationToken) {
            window.location.assign(loginUrl);
            return;
        }
        if (!window.confirm("Подати заявку на аукціон?")) return;

        pendingApplications.add(object.id);
        button.disabled = true;
        let message;
        try {
            const result = await request("SubmitApplication", { id: object.id, token: applicationToken });
            if (result === "login") {
                window.location.assign(loginUrl);
                return;
            }
            if (result === "submitted") {
                object.applied = true;
                message = "Заявку подано.";
            } else {
                message = "Подання заявки для цього об’єкта зараз недоступне.";
            }
            object.canApply = false;
            const index = rows.indexOf(object);
            const item = index < 0 ? null : $("list").querySelector('[data-index="' + index + '"]');
            if (item) item.outerHTML = card(object, index);
            if (detailObject === object) {
                detailTrigger = $("list").querySelector('[data-index="' + index + '"] [data-action="details"]');
                showDetails(object);
            }
        } catch (error) {
            message = "Не вдалося подати заявку. Спробуйте ще раз.";
        } finally {
            pendingApplications.delete(object.id);
            if (object.canApply) button.disabled = false;
        }

        const feedback = detailObject === object ? $("detailFeedback") : $("applicationFeedback");
        feedback.textContent = message;
        feedback.hidden = false;
    }

    async function openGallery(object, button) {
        const version = ++galleryRequest;
        galleryObject = object;
        galleryTrigger = button;
        photoIds = [];
        photoIndex = 0;
        $("galleryImage").hidden = true;
        $("photoNav").hidden = true;
        $("photoMessage").textContent = "Завантаження…";
        $("downloadPhotos").href = "Report1NFFreeShowPhotosPdf.aspx?id=" + encodeURIComponent(object.id) + "&jpeg=1";
        $("gallery").hidden = false;
        document.body.classList.add("overlay-open");
        $("closeGallery").focus();
        try {
            const photos = await request("ReadPhotos", { id: object.id });
            if (version !== galleryRequest) return;
            photoIds = photos;
            if (photoIds.length) showPhoto(0);
            else $("photoMessage").textContent = "Фото для перегляду відсутні.";
        } catch (error) {
            if (version === galleryRequest) $("photoMessage").textContent = "Не вдалося завантажити фото.";
        }
    }

    function showPhoto(index) {
        if (index < 0 || index >= photoIds.length) return;
        photoIndex = index;
        const image = $("galleryImage");
        const url = new URL(window.location.href);
        url.hash = "";
        url.searchParams.set("mobileObjectId", galleryObject.id);
        url.searchParams.set("mobilePhotoId", photoIds[index]);
        image.alt = "Фото " + (index + 1) + " об’єкта № " + galleryObject.id;
        image.src = url.href;
        image.hidden = false;
        $("photoMessage").textContent = "";
        $("photoCount").textContent = (index + 1) + " / " + photoIds.length;
        $("photoNav").hidden = photoIds.length < 2;
        $("prevPhoto").disabled = index === 0;
        $("nextPhoto").disabled = index === photoIds.length - 1;
    }

    function closeGallery() {
        ++galleryRequest;
        $("gallery").hidden = true;
        $("galleryImage").removeAttribute("src");
        document.body.classList.toggle("overlay-open", detailObject != null);
        if (galleryTrigger?.isConnected) galleryTrigger.focus();
        else if (detailObject) $("back").focus();
        else $("q").focus();
    }

    function showFilters(open) {
        $("sheet").hidden = !open;
        $("shade").hidden = !open;
        document.body.classList.toggle("overlay-open", open);
        (open ? $("fMin") : $("openF")).focus();
    }

    $("q").addEventListener("input", () => {
        clearTimeout(searchTimer);
        ++requestVersion;
        $("more").disabled = true;
        $("loadError").hidden = true;
        searchTimer = setTimeout(() => load(), 250);
    });
    $("openF").addEventListener("click", () => {
        $("fMin").value = filters.min == null ? "" : filters.min;
        $("fMax").value = filters.max == null ? "" : filters.max;
        $("fDist").value = filters.district;
        $("fStreet").value = filters.street;
        $("filterError").hidden = true;
        showFilters(true);
    });
    $("shade").addEventListener("click", () => showFilters(false));
    $("resetF").addEventListener("click", () => {
        ["fMin", "fMax", "fDist", "fStreet"].forEach(id => { $(id).value = ""; });
        $("filterError").hidden = true;
    });
    $("applyF").addEventListener("click", () => {
        const min = $("fMin").value === "" ? null : $("fMin").valueAsNumber;
        const max = $("fMax").value === "" ? null : $("fMax").valueAsNumber;
        const valid = $("fMin").validity.valid && $("fMax").validity.valid &&
            (min == null || max == null || min <= max);
        $("filterError").hidden = valid;
        if (!valid) return;
        filters = { min, max, district: $("fDist").value, street: $("fStreet").value.trim() };
        $("fcount").textContent = Number(min != null || max != null) + Number(!!filters.district) + Number(!!filters.street);
        $("fcount").hidden = $("fcount").textContent === "0";
        showFilters(false);
        clearTimeout(searchTimer);
        load();
    });
    $("more").addEventListener("click", () => load(true));
    $("retry").addEventListener("click", () => load(retryAppend));
    $("list").addEventListener("click", event => {
        if (event.target.closest("a")) return;
        const selected = event.target.closest(".card");
        if (!selected) return;
        const object = rows[Number(selected.dataset.index)];
        if (handleAction(event, object)) return;
        detailTrigger = selected.querySelector('[data-action="details"]');
        showDetails(object);
    });
    $("closeGallery").addEventListener("click", closeGallery);
    $("prevPhoto").addEventListener("click", () => showPhoto(photoIndex - 1));
    $("nextPhoto").addEventListener("click", () => showPhoto(photoIndex + 1));
    $("galleryImage").addEventListener("error", () => {
        $("galleryImage").hidden = true;
        $("photoMessage").textContent = "Не вдалося відкрити це фото.";
    });
    document.addEventListener("keydown", event => {
        if (!$("gallery").hidden) {
            if (event.key === "Escape") closeGallery();
            if (event.key === "ArrowLeft") showPhoto(photoIndex - 1);
            if (event.key === "ArrowRight") showPhoto(photoIndex + 1);
            return;
        }
        if (event.key !== "Escape") return;
        if (!$("sheet").hidden) showFilters(false);
        else if ($("detail").classList.contains("open")) closeDetails();
    });
    load();
})();
