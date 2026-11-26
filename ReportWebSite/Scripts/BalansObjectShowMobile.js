(() => {
    "use strict";

    const $ = id => document.getElementById(id);
    const emptyFilters = () => ({ min: null, max: null, district: "", street: "" });
    const formatters = [2, 3].map(digits => new Intl.NumberFormat("uk-UA", {
        minimumFractionDigits: digits,
        maximumFractionDigits: digits
    }));
    const number = (value, digits = 2) => value == null ? "—" : formatters[digits - 2].format(value);
    const escape = value => String(value == null || value === "" ? "—" : value)
        .replace(/[&<>"]/g, character => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[character]);

    let filters = emptyFilters();
    let rows = [];
    let hasOptions = false;
    let requestVersion = 0;
    let searchTimer;
    let retryAppend = false;
    let detailTrigger;

    function card(object, index) {
        return `<article class="card" data-index="${index}">
            <div class="top">
                <div><div class="addr">${escape(object.street)}, ${escape(object.house)}</div>
                <div class="meta">${escape(object.dist)} р-н · ${escape(object.type)}${object.purpose ? " · " + escape(object.purpose) : ""}</div></div>
                <div class="area">${number(object.area)}<small> м²</small></div>
            </div>
            ${object.name ? '<div class="name">' + escape(object.name) + "</div>" : ""}
            <span class="status ${object.state === "Задовільний" ? "" : "warn"}">${escape(object.state)}</span>
            <div class="holder">${escape(object.holder)}</div>
            <div class="acts"><button type="button">Деталі →</button></div>
        </article>`;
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
            const response = await fetch("BalansObjectShowMobile.aspx/ReadObjects", {
                method: "POST",
                headers: { "Content-Type": "application/json; charset=utf-8" },
                body: JSON.stringify({
                    ...filters, query: $("q").value.trim(), offset, includeOptions: !hasOptions
                })
            });
            if (!response.ok) throw new Error("Report request failed");
            const { d: result } = await response.json();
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
        const row = (name, value) => `<div class="row"><span>${name}</span><span>${value}</span></div>`;
        $("detail").innerHTML = `
            <header><div class="bar"><button type="button" class="ibtn" id="back" aria-label="Назад">←</button><h1>Об’єкт на балансі</h1></div></header>
            <div class="sec"><h3>Об’єкт</h3>${row("Назва", escape(object.name))}${row("Вид", escape(object.kind))}
                ${row("Тип", escape(object.type))}${row("Стан", escape(object.state))}${row("Призначення", escape(object.purpose))}
                ${row("Сфера діяльності", escape(object.sphere))}</div>
            <div class="sec"><h3>Адреса</h3>${row("Район", escape(object.dist))}${row("Вулиця", escape(object.street))}
                ${row("Будинок", escape(object.house))}</div>
            <div class="sec"><h3>Площа і вартість</h3>${row("Площа нежилих приміщень", number(object.area) + " м²")}
                ${row("Первісна (переоцінена) вартість", number(object.cost, 3) + " тис. грн")}
                ${row("Залишкова вартість", number(object.rest, 3) + " тис. грн")}</div>
            <div class="sec"><h3>Державний реєстр</h3>${row("Номер запису про право власності", escape(object.reg))}</div>
            <div class="sec"><h3>Балансоутримувач</h3>${row("Назва", escape(object.holder))}${row("Код ЄДРПОУ", escape(object.edrpou))}</div>
            <div class="sec">${row("Дата актуальності", escape(object.date))}</div>`;
        $("detail").classList.add("open");
        $("detail").scrollTop = 0;
        document.body.classList.add("overlay-open");
        $("back").addEventListener("click", closeDetails);
        $("back").focus();
    }

    function closeDetails() {
        $("detail").classList.remove("open");
        document.body.classList.remove("overlay-open");
        detailTrigger.focus();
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
        const selected = event.target.closest(".card");
        if (!selected) return;
        detailTrigger = selected.querySelector("button");
        showDetails(rows[Number(selected.dataset.index)]);
    });
    document.addEventListener("keydown", event => {
        if (event.key !== "Escape") return;
        if (!$("sheet").hidden) showFilters(false);
        else if ($("detail").classList.contains("open")) closeDetails();
    });
    load();
})();
