(() => {
    "use strict";
    const $ = selector => document.querySelector(selector);
    const all = selector => [...document.querySelectorAll(selector)];
    const nav = all("#navigation a");
    const pages = all("article");
    const symbols = all(".symbol");
    const modal = $("dialog");
    const query = $(".query input");
    const filter = $("#filter");
    let active, headings = [], choice = 0, toastTimer;

    function menu(open) {
        document.body.classList.toggle("open", open);
        $("#menu").setAttribute("aria-expanded", String(open));
        $("#navigation").inert = !open && matchMedia("(max-width:850px)").matches;
    }
    $("#menu").onclick = () => menu(!document.body.classList.contains("open"));
    $("#shade").onclick = () => menu(false);
    matchMedia("(max-width:850px)").addEventListener("change", () => menu(false));
    $("#theme").onclick = () => {
        const root = document.documentElement;
        root.dataset.theme = root.dataset.theme === "dark" ? "light" : "dark";
        try { localStorage.setItem("ksl-theme", root.dataset.theme); } catch {}
    };

    function applyFilter() {
        const terms = filter.value.trim().toLowerCase().split(/\s+/);
        let matched = 0;
        for (const el of symbols) {
            const text = el.textContent.toLowerCase();
            el.hidden = !terms.every(t => text.includes(t));
            if (!el.hidden) matched++;
        }
        all(".namespace").forEach(el => el.hidden = !el.querySelector(".symbol:not([hidden])"));
        $("#count").textContent = matched + " / " + symbols.length;
    }
    filter.oninput = applyFilter;

    const link = (target, title) => {
        const a = document.createElement("a");
        a.href = "#" + target;
        a.textContent = title;
        return a;
    };
    function highlightHeading() {
        const current = headings.filter(h => !h.closest("[hidden]") && h.getBoundingClientRect().top < 132).pop();
        for (const a of all("#toc a")) {
            if (current && a.hash === "#" + current.id) a.setAttribute("aria-current", "location");
            else a.removeAttribute("aria-current");
        }
    }
    function route() {
        menu(false);
        if (modal.open) modal.close();
        const target = document.getElementById(location.hash.slice(1));
        if (target === $("main") && active) { target.focus(); return; }
        active = target?.closest("article") || pages[0];
        for (const a of pages) a.hidden = a !== active;
        document.title = active.dataset.title + " · KSL Docs";
        for (const a of nav) {
            if (a.hash === "#" + active.id) {
                a.setAttribute("aria-current", "page");
                const bounds = a.getBoundingClientRect();
                if (bounds.top < 70 || bounds.bottom > innerHeight)
                    $("#navigation").scrollTop += bounds.top - innerHeight / 2;
            } else a.removeAttribute("aria-current");
        }
        headings = [...active.querySelectorAll("h2[id],h3[id]")];
        const toc = $("#toc");
        toc.replaceChildren();
        if (headings.length) {
            const h = document.createElement("h2");
            h.textContent = "On this page";
            toc.append(h, ...headings.map(el => link(el.id, el.textContent)));
        }
        if (active.id === "reference") {
            filter.value = "";
            applyFilter();
            if (target?.classList.contains("symbol")) target.open = true;
        }
        if (!target || active === target || !target.closest("article")) scrollTo(0,0);
        else target.scrollIntoView({block: "start"});
        highlightHeading();
    }
    if ("scrollRestoration" in history) history.scrollRestoration = "manual";
    window.addEventListener("hashchange", route);
    window.addEventListener("scroll", highlightHeading, {passive: true});
    document.addEventListener("click", e => {
        const a = e.target.closest('a[href^="#"]');
        if (a && a.hash === location.hash && !e.ctrlKey && !e.metaKey) {
            e.preventDefault();
            route();
        }
    });
    for (const button of all(".copy")) {
        button.onclick = async () => {
            const code = button.closest(".snippet").querySelector("code");
            let text;
            try {
                await navigator.clipboard.writeText(code.textContent);
                text = "Code copied";
            } catch {
                const r = document.createRange();
                r.selectNodeContents(code);
                const selection = window.getSelection();
                selection.removeAllRanges();
                selection.addRange(r);
                text = "Code selected. Use Copy to save it.";
            }
            $("#notice").textContent = text;
            clearTimeout(toastTimer);
            toastTimer = setTimeout(() => $("#notice").textContent = "", 2200);
        };
    }

    const items = [...pages, ...all("article:not(#reference) h2"), ...symbols].map(el => {
        const page = el.closest("article");
        const symbol = el.classList.contains("symbol");
        const title = symbol ? el.id : el.dataset.title || el.textContent;
        const group = el === page ? page.dataset.group : page.dataset.title;
        const body = page.id === "reference" && !symbol ? "" : el.textContent;
        return {title, group, id:el.id, name:title.toLowerCase(), text:(title+" "+body).toLowerCase()};
    });
    function results() {
        const search = query.value.trim().toLowerCase().replace(/\(\)$/, "");
        const terms = search.split(/\s+/);
        const rank = x => x.name === search ? 0 : x.name.startsWith(search) ? 1 :
            x.name.includes("." + search) ? 2 : x.name.includes(search) ? 3 : 4;
        const list = items.filter(x => terms.every(t => x.text.includes(t)))
            .sort((a,b) => rank(a)-rank(b)).slice(0,24);
        const box = $("#results");
        box.replaceChildren();
        choice = 0;
        list.forEach((item,i) => {
            const a = link(item.id,item.title);
            a.className = i ? "hit" : "hit active";
            const label = document.createElement("small");
            label.textContent = item.group;
            a.append(label);
            a.onclick = () => modal.close();
            box.append(a);
        });
        if (!list.length) box.textContent = "No matches. Try altitude, holdHeading or fuel.";
        box.scrollTop = 0;
    }
    function search() {
        menu(false);
        query.value = "";
        results();
        modal.showModal();
        query.focus();
    }
    query.oninput = results;
    $("#search").onclick = search;
    $("#close").onclick = () => modal.close();
    modal.onclick = e => { if (e.target === modal) modal.close(); };
    document.addEventListener("keydown", e => {
        if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
            e.preventDefault();
            if (!modal.open) search();
        }
        if (e.key === "Escape" && !modal.open) menu(false);
        if (!modal.open || e.target !== query) return;
        const hits = all(".hit");
        if (!hits.length) return;
        if (e.key === "Enter") { e.preventDefault(); hits[choice].click(); }
        if (e.key === "ArrowUp" || e.key === "ArrowDown") {
            e.preventDefault();
            hits[choice].classList.remove("active");
            choice = (choice + (e.key === "ArrowDown" ? 1 : -1) + hits.length) % hits.length;
            hits[choice].classList.add("active");
            hits[choice].scrollIntoView({block:"nearest"});
        }
    });
    route();
})();
