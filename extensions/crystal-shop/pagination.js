"use strict";

// This script runs in the shop page's world so it can share the site's list cursor.
(() => {
    const category = /^\/shop\/item\/(?:[a-z][a-z0-9_]*|MainCategory\/\d+\/\d+)\/?$/i;
    if (location.origin !== "https://www.ff14.co.kr" || !category.test(location.pathname)) return;

    const list = document.querySelector("ul#item_li");
    const loader = window.ListDataBind;
    if (!list || list.dataset.dbtwPagination === "ready" ||
        typeof loader !== "function" || !loader.toString().includes("/shop/Item/ListAdd")) return;
    const types = [...new Set([...document.scripts].flatMap(script =>
        [...script.textContent.matchAll(/\bListDataBind\(\s*['"]([a-z][a-z0-9_]{0,39})['"]\s*\)/gi)]
            .map(match => match[1])))];
    if (types.length !== 1) return;

    const idOf = row => {
        const href = row.querySelector(":scope > a[href]")?.getAttribute("href");
        return /^\/shop\/home\/detail\/([1-9]\d{0,5})\/?$/i.exec(href)?.[1];
    };
    list.dataset.dbtwPagination = "ready";
    document.addEventListener("dbtw-crystal-next-page", async () => {
        const finish = result => document.dispatchEvent(new CustomEvent("dbtw-crystal-page-result", { detail: result }));
        if (!list.isConnected || document.getElementById("item_li") !== list) return finish("unsupported");
        const { pageNo, totalPage, totalCnt, isAjaxRun, SearchTxt, FilterNo, GroupNoList, SortNum } = window;
        if (!Number.isInteger(pageNo) || pageNo < 1 || !Number.isInteger(totalPage) ||
            totalPage < pageNo || totalPage > 1000 || !Number.isInteger(totalCnt) || totalCnt < 0 ||
            typeof isAjaxRun !== "boolean" ||
            ![SearchTxt, FilterNo, GroupNoList, SortNum].every(value => typeof value === "string"))
            return finish("unsupported");
        if (pageNo >= totalPage) return finish("end");
        if (isAjaxRun) return finish("busy");

        window.isAjaxRun = true;
        let result = "error";
        try {
            const body = new URLSearchParams({
                PageNo: pageNo + 1, Type: types[0], SearchTxt, FilterNo, GroupNoList, SortNum, PreTotalCnt: totalCnt,
            });
            const response = await fetch("/shop/Item/ListAdd", {
                method: "POST", body, headers: { "X-Requested-With": "XMLHttpRequest" },
                redirect: "error", signal: AbortSignal.timeout(10000),
            });
            if (!response.ok || !response.headers.get("Content-Type")?.includes("text/html")) return;
            const markup = new DOMParser().parseFromString(await response.text(), "text/html");
            const rows = [...markup.body.children];
            if (!rows.length || !rows.every(row =>
                row.matches("li") && idOf(row) && !row.querySelector("script, iframe, object, embed, form")) ||
                !list.isConnected || document.getElementById("item_li") !== list || window.pageNo !== pageNo) return;
            const existing = new Set([...list.children].map(idOf));
            for (const row of rows) {
                const id = idOf(row);
                if (existing.has(id)) continue;
                existing.add(id);
                list.append(row);
            }
            window.pageNo = pageNo + 1;
            result = window.pageNo >= totalPage ? "end" : "loaded";
        } catch { /* Leave the native cursor available for retry. */ }
        finally {
            window.isAjaxRun = false;
            finish(result);
        }
    });
})();
