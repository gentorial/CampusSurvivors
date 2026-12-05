(function () {
  const DATA = window.CAMPUS_DATA;
  const ART = DATA.artRoot;

  const state = {
    view: "backpack",
    preset: "mid",
    bgMapId: "sakura_avenue",
    showGrid: false,
    githubMode: "corner",

    bpSelectedCoreIdx: 0,

    codexTab: "weapons",
    weaponFilter: "ALL",
    partFilter: "ALL",
    codexCoreId: "frost",
    codexMapId: "sakura_avenue",
    codexSelection: null,

    menuModal: null,
    volume: 0.8,
    showFps: true
  };

  let currentScale = 1;

  const byId = (arr, id) => arr.find((x) => x.id === id);
  const weaponById = (id) => byId(DATA.weapons, id);
  const partById = (id) => byId(DATA.parts, id);
  const coreById = (id) => byId(DATA.cores, id);
  const relicById = (id) => byId(DATA.relics, id);
  const mapById = (id) => byId(DATA.maps, id);

  function findCoreNode(core, nodeId) {
    if (!core) return null;
    for (const b of core.branches) {
      for (const n of b.nodes) {
        if (n.id === nodeId) return { branch: b, node: n };
      }
    }
    return null;
  }

  function showToast(msg) {
    const stage = document.getElementById("stage");
    const old = stage.querySelector(".toast-banner");
    if (old) old.remove();
    const el = document.createElement("div");
    el.className = "toast-banner";
    el.textContent = msg;
    stage.appendChild(el);
    setTimeout(() => { if (el.parentNode) el.remove(); }, 2200);
  }

  function fitStage() {
    const vp = document.getElementById("viewport");
    const stage = document.getElementById("stage");
    const sx = (vp.clientWidth - 20) / 1920;
    const sy = (vp.clientHeight - 20) / 1080;
    currentScale = Math.max(0.25, Math.min(sx, sy, 1));
    stage.style.transform = `scale(${currentScale})`;
  }

  // ── 全局 Hover 浮层（锚定在 1920×1080 舞台坐标系内，自动防出屏）──
  function getTipEl() {
    let tip = document.getElementById("hover-tip");
    if (!tip) {
      tip = document.createElement("div");
      tip.id = "hover-tip";
      tip.className = "hover-tip";
      document.getElementById("stage").appendChild(tip);
    }
    return tip;
  }

  function hideHoverTip() {
    const tip = document.getElementById("hover-tip");
    if (tip) tip.classList.remove("show");
  }

  function stripRankPrefix(str) {
    return String(str || "—").replace(/^(1级|满级)\s*/, "");
  }

  function positionHoverTip(clientX, clientY) {
    const tip = getTipEl();
    const stage = document.getElementById("stage");
    const stageRect = stage.getBoundingClientRect();
    const stageW = stage.offsetWidth || 1920;
    const stageH = stage.offsetHeight || 1080;

    const x = (clientX - stageRect.left) / currentScale;
    const y = (clientY - stageRect.top) / currentScale;

    const tipW = tip.offsetWidth || 390;
    const tipH = tip.offsetHeight || 160;
    const pad = 20;
    const margin = 24;

    let left = x + pad;
    let top = y + pad;
    if (left + tipW > stageW - margin) left = x - tipW - pad;
    if (top + tipH > stageH - margin) top = y - tipH - pad;

    left = Math.max(margin, Math.min(left, stageW - tipW - margin));
    top = Math.max(margin, Math.min(top, stageH - tipH - margin));

    tip.style.left = `${left}px`;
    tip.style.top = `${top}px`;
  }

  function showHoverTip(e, info) {
    const tip = getTipEl();
    const headHtml = (info.title || info.tag)
      ? `<div class="ht-head"><div>
          ${info.title ? `<div class="ht-title">${info.title}</div>` : ""}
          ${info.tag ? `<div class="ht-tag" style="color:${info.color || "#9fd4ff"}">${info.tag}</div>` : ""}
        </div></div>`
      : "";
    const kvHtml = info.kvs && info.kvs.length
      ? `<div class="ht-grid">${info.kvs.map(([k, v, bonus]) =>
          `<div class="ht-kv"><span>${k}</span><b class="${bonus ? "bonus" : ""}">${v}</b></div>`
        ).join("")}</div>`
      : "";

    tip.innerHTML = `
      ${headHtml}
      ${kvHtml}
      ${info.desc ? `<div class="ht-desc">${info.desc}</div>` : ""}
    `;
    tip.classList.add("show");
    positionHoverTip(e.clientX, e.clientY);
  }

  function bindHover(el, infoFn) {
    el.addEventListener("mouseenter", (e) => {
      e.stopPropagation();
      showHoverTip(e, infoFn());
    });
    el.addEventListener("mousemove", (e) => {
      e.stopPropagation();
      positionHoverTip(e.clientX, e.clientY);
    });
    el.addEventListener("mouseleave", () => hideHoverTip());
  }

  function renderProtoBar() {
    document.querySelectorAll("[data-view]").forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.view === state.view);
    });
    document.querySelectorAll("[data-preset]").forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.preset === state.preset);
    });
    document.querySelectorAll("[data-ghmode]").forEach((btn) => {
      btn.classList.toggle("active", btn.dataset.ghmode === state.githubMode);
    });
    document.getElementById("preset-group").style.display = state.view === "backpack" ? "flex" : "none";
    document.getElementById("ghmode-group").style.display = state.view === "menu" ? "flex" : "none";
    document.getElementById("btn-grid").classList.toggle("active", state.showGrid);
    document.getElementById("stage").classList.toggle("show-grid", state.showGrid);

    const m = mapById(state.bgMapId) || DATA.maps[0];
    document.getElementById("stage-bg").style.backgroundImage = `url("${ART + m.bg}")`;
  }

  // ══════════════════════════════════════════════════
  //  1. 局内背包（极简两栏 + 顶栏角色胶囊，所有属性与细节 Hover 显示）
  // ══════════════════════════════════════════════════
  function renderBackpack(root) {
    hideHoverTip();
    const preset = DATA.backpackPresets[state.preset] || DATA.backpackPresets.mid;
    if (state.bpSelectedCoreIdx >= preset.cores.length) state.bpSelectedCoreIdx = 0;

    const hpPct = Math.max(0, Math.min(100, Math.round((preset.hp / preset.maxHp) * 100)));

    let weaponRowsHtml = "";
    for (let slot = 0; slot < 4; slot++) {
      const owned = preset.weapons[slot];
      if (!owned) {
        weaponRowsHtml += `
          <div class="weapon-row empty">
            <div class="weapon-row-left">
              <div class="weapon-icon-frame empty-slot"></div>
            </div>
            <div class="parts-strip">
              <div class="part-slot empty"></div><div class="part-slot empty"></div><div class="part-slot empty"></div><div class="part-slot empty"></div><div class="part-slot empty"></div>
            </div>
          </div>`;
        continue;
      }
      const w = weaponById(owned.id);
      const t = DATA.tiers[w.tier] || DATA.tiers.Normal;

      let partsHtml = "";
      for (let pIdx = 0; pIdx < 5; pIdx++) {
        const pid = owned.parts[pIdx];
        if (!pid) {
          partsHtml += `<div class="part-slot empty"></div>`;
        } else {
          const p = partById(pid);
          const pt = DATA.tiers[p.rarity] || DATA.tiers.Normal;
          partsHtml += `
            <div class="part-slot filled" data-bp-part="${p.id}" style="border-color:${pt.edge}">
              <img class="pixel-img" src="${ART + p.icon}" alt="${p.name}">
            </div>`;
        }
      }

      weaponRowsHtml += `
        <div class="weapon-row" data-bp-weapon="${w.id}" data-bp-wlv="${owned.level}">
          <div class="weapon-row-left">
            <div class="weapon-icon-frame" style="border-color:${t.edge}">
              <img class="pixel-img" src="${ART + w.icon}" alt="${w.name}">
            </div>
            <div class="weapon-name-col">
              <div class="weapon-name">${w.name}</div>
              <span class="lv-pill">Lv.${owned.level}</span>
            </div>
          </div>
          <div class="parts-strip">${partsHtml}</div>
        </div>`;
    }

    let coreBadgesHtml = "";
    for (let i = 0; i < 3; i++) {
      const ownedCore = preset.cores[i];
      if (!ownedCore) {
        coreBadgesHtml += `<div class="core-badge empty"></div>`;
      } else {
        const c = coreById(ownedCore.id);
        const sel = i === state.bpSelectedCoreIdx ? "selected" : "";
        coreBadgesHtml += `
          <div class="core-badge ${sel}" data-bp-core-idx="${i}" style="border-color:${c.color}">
            <img class="pixel-img" src="${ART + c.icon}" alt="${c.name}">
            <div class="core-badge-title">${c.short} · ${c.faculty}</div>
          </div>`;
      }
    }

    let coreNodesHtml = "";
    const activeOwnedCore = preset.cores[state.bpSelectedCoreIdx];
    if (activeOwnedCore) {
      const c = coreById(activeOwnedCore.id);
      coreNodesHtml = activeOwnedCore.nodes.map((un) => {
        const info = findCoreNode(c, un.id);
        if (!info) return "";
        return `
          <div class="node-chip" data-bp-node-core="${c.id}" data-bp-node-id="${un.id}" data-bp-node-rank="${un.rank}" data-bp-node-max="${un.max}">
            <span>${info.node.name}</span>
            <span class="node-rank">${un.rank}/${un.max}</span>
          </div>`;
      }).join("");
    }

    let relicHtml = "";
    const relicSlots = Math.max(5, preset.relics.length);
    for (let i = 0; i < relicSlots; i++) {
      const rid = preset.relics[i];
      if (!rid) {
        relicHtml += `<div class="relic-mini empty"></div>`;
      } else {
        const r = relicById(rid);
        relicHtml += `
          <div class="relic-mini" data-bp-relic="${r.id}">
            <img class="pixel-img" src="${ART + r.icon}" alt="${r.name}">
          </div>`;
      }
    }

    root.innerHTML = `
      <div class="modal-mask">
        <div class="glass-window">
          <div class="win-header">
            <div class="bp-header-left">
              <div class="win-title">背包</div>
              <div class="hero-pill" id="bp-hero-pill">
                <div class="hero-pill-avatar">
                  <img class="pixel-img" src="${ART}Art/Player/walk/front_1.png" alt="">
                </div>
                <span class="hero-pill-lv">Lv.${preset.level}</span>
                <div class="hero-pill-hp">
                  <div class="hero-pill-hp-fill" style="width:${hpPct}%"></div>
                  <div class="hero-pill-hp-text">${preset.hp} / ${preset.maxHp}</div>
                </div>
                <span class="hero-pill-map">${preset.mapName}</span>
              </div>
            </div>
            <div class="win-actions">
              <button class="ugui-btn" id="bp-close">返回</button>
            </div>
          </div>

          <div class="bp-body-clean">
            <div class="sub-box bp-weapons-col">
              <div class="section-heading">武器</div>
              <div class="weapon-slot-list">${weaponRowsHtml}</div>
            </div>

            <div class="bp-side-col">
              <div class="sub-box bp-core-box">
                <div class="section-heading">核心</div>
                <div class="core-slots-row">${coreBadgesHtml}</div>
                <div class="core-nodes-wrap scroll-area">${coreNodesHtml}</div>
              </div>

              <div class="sub-box bp-relic-box">
                <div class="section-heading" style="color:#ffd479">圣遗物</div>
                <div class="bp-relic-grid scroll-area">${relicHtml}</div>
              </div>
            </div>
          </div>
        </div>
      </div>
    `;

    document.getElementById("bp-close").onclick = () => switchView("menu");

    // 悬停角色胶囊 → 只展开 8 项属性（不重复头像/等级/地图）
    bindHover(document.getElementById("bp-hero-pill"), () => ({
      kvs: preset.stats.map((s) => [s.label, s.value, s.bonus])
    }));

    // 悬停武器横卡 → 只显示类型/数值/特性（不重复图标与名字）
    root.querySelectorAll("[data-bp-weapon]").forEach((el) => {
      bindHover(el, () => {
        const w = weaponById(el.dataset.bpWeapon);
        const lv = Number(el.dataset.bpWlv);
        const t = DATA.tiers[w.tier] || DATA.tiers.Normal;
        const dmgScale = (1 + 0.12 * (lv - 1)).toFixed(2);
        const cdScale = Math.max(0.45, 1 - 0.06 * (lv - 1)).toFixed(2);
        return {
          color: t.edge,
          tag: `${t.label} · ${DATA.weaponTypeLabels[w.type]}`,
          kvs: [
            ["倍率", `${w.dmg}× (×${dmgScale})`],
            ["冷却", w.cd > 0 ? `${(w.cd * cdScale).toFixed(2)}s` : "环绕"],
            ["范围", w.range],
            ["穿透", w.pierce]
          ],
          desc: w.hint
        };
      });
    });

    // 悬停配件小格 → 名称 + 类型 + 效果（不重复图标）
    root.querySelectorAll("[data-bp-part]").forEach((el) => {
      bindHover(el, () => {
        const p = partById(el.dataset.bpPart);
        const t = DATA.tiers[p.rarity] || DATA.tiers.Normal;
        return {
          color: t.edge,
          title: p.name,
          tag: `${t.label} · ${p.fit}`,
          desc: p.desc
        };
      });
    });

    // 核心点击切换 + 悬停看定位与根被动（不重复图标）
    root.querySelectorAll("[data-bp-core-idx]").forEach((el) => {
      const idx = Number(el.dataset.bpCoreIdx);
      const c = coreById(preset.cores[idx].id);
      el.addEventListener("click", () => {
        state.bpSelectedCoreIdx = idx;
        render();
      });
      bindHover(el, () => ({
        color: c.color,
        title: c.name,
        tag: c.role,
        desc: c.rootStats
      }));
    });

    // 节点悬停看分支与数值（去掉重复的“1级/满级”前缀与节点名）
    root.querySelectorAll("[data-bp-node-id]").forEach((el) => {
      bindHover(el, () => {
        const c = coreById(el.dataset.bpNodeCore);
        const info = findCoreNode(c, el.dataset.bpNodeId);
        return {
          color: c.color,
          tag: `${info.branch.name} · ${info.branch.tag}`,
          kvs: [
            ["1 级", stripRankPrefix(info.node.ranks[0])],
            ["满级", stripRankPrefix(info.node.ranks[1])]
          ],
          desc: info.node.desc
        };
      });
    });

    // 圣遗物悬停看名称和效果（不重复图标）
    root.querySelectorAll("[data-bp-relic]").forEach((el) => {
      bindHover(el, () => {
        const r = relicById(el.dataset.bpRelic);
        return {
          color: "#ffcc59",
          title: r.name,
          tag: r.tag,
          desc: r.desc
        };
      });
    });
  }

  // ══════════════════════════════════════════════════
  //  2. 图鉴（精简标题 + 5 分页 + 三选一同款原画竖卡）
  // ══════════════════════════════════════════════════
  function buildDetailCardHtml(sel) {
    if (!sel) return "";
    let face = "Art/UI/Cards/face_normal.png";
    let title = "", tag = "", tagColor = "#8fd0ff", icon = "", comment = "", stats = [], desc = "";

    if (sel.kind === "weapon") {
      const w = sel.item;
      const t = DATA.tiers[w.tier] || DATA.tiers.Normal;
      face = t.face;
      title = w.name;
      tag = `${t.label} · ${DATA.weaponTypeLabels[w.type]}`;
      tagColor = t.edge;
      icon = w.icon;
      comment = w.hint;
      stats = [
        ["倍率", `${w.dmg}×`],
        ["冷却", w.cd > 0 ? `${w.cd}s` : "环绕"],
        ["范围", w.range],
        ["穿透", w.pierce]
      ];
      desc = w.detail;
    } else if (sel.kind === "part") {
      const p = sel.item;
      const t = DATA.tiers[p.rarity] || DATA.tiers.Normal;
      face = t.face;
      title = p.name;
      tag = `${t.label} · ${p.fit}`;
      tagColor = t.edge;
      icon = p.icon;
      comment = "";
      stats = [];
      desc = p.desc;
    } else if (sel.kind === "core") {
      const c = sel.item;
      face = c.face;
      title = `${c.faculty} · ${c.name}`;
      tag = `${c.short}核心`;
      tagColor = c.color;
      icon = c.icon;
      comment = c.role;
      stats = [];
      desc = c.rootStats;
    } else if (sel.kind === "coreNode") {
      const { core, branch, node } = sel.item;
      face = core.face;
      title = node.name;
      tag = `${branch.name} · ${node.tier}`;
      tagColor = core.color;
      icon = core.icon;
      comment = branch.tag;
      stats = [
        ["1 级", stripRankPrefix(node.ranks[0])],
        ["满级", stripRankPrefix(node.ranks[1])]
      ];
      desc = node.desc;
    } else if (sel.kind === "relic") {
      const r = sel.item;
      face = "Art/UI/Cards/face_legendary.png";
      title = r.name;
      tag = r.tag;
      tagColor = "#ffcc59";
      icon = r.icon;
      comment = "";
      stats = [];
      desc = r.desc;
    } else if (sel.kind === "enemy") {
      const e = sel.item;
      const map = sel.extra;
      const rankMap = {
        Normal: { label: "普通", face: "Art/UI/Cards/face_normal.png", color: "#9eb2cc" },
        Elite: { label: "精英", face: "Art/UI/Cards/face_epic.png", color: "#bd85ff" },
        Boss: { label: "BOSS", face: "Art/UI/Cards/face_legendary.png", color: "#ff7e66" }
      };
      const rm = rankMap[e.rank] || rankMap.Normal;
      face = rm.face;
      title = e.name;
      tag = `${rm.label} · ${map.name}`;
      tagColor = rm.color;
      icon = e.icon;
      comment = e.res;
      stats = [
        ["生命", `${e.hp}`],
        ["防御", `${e.def}`],
        ["移速", e.spd],
        ["地图", map.name]
      ];
      desc = e.skill;
    }

    return `
      <div class="detail-card-shell" id="codex-detail-card">
        <img class="detail-card-face" src="${ART + face}" alt="">
        <div class="detail-card-mask">
          <div class="dc-title">${title}</div>
          <div class="dc-tag" style="color:${tagColor}">${tag}</div>
          <div class="dc-icon-wrap">
            <img class="pixel-img" src="${ART + icon}" alt="${title}">
          </div>
          ${comment ? `<div class="dc-comment">${comment}</div>` : ""}
          ${stats.length ? `<div class="dc-stats">${stats.map(([k, v]) => `<div class="dc-stat-item">${k}<b>${v}</b></div>`).join("")}</div>` : ""}
          <div class="dc-desc scroll-area">${desc}</div>
        </div>
      </div>
    `;
  }

  function filteredWeapons() {
    if (state.weaponFilter === "ALL") return DATA.weapons;
    if (state.weaponFilter === "Special") return DATA.weapons.filter((w) => w.type === "C4" || w.type === "Boomerang");
    return DATA.weapons.filter((w) => w.type === state.weaponFilter);
  }

  function filteredParts() {
    if (state.partFilter === "ALL") return DATA.parts;
    return DATA.parts.filter((p) => p.fitKey === state.partFilter);
  }

  function ensureCodexSelection() {
    if (state.codexTab === "weapons") {
      const list = filteredWeapons();
      if (!state.codexSelection || state.codexSelection.kind !== "weapon" || !list.includes(state.codexSelection.item)) {
        state.codexSelection = list[0] ? { kind: "weapon", item: list[0] } : null;
      }
    } else if (state.codexTab === "parts") {
      const list = filteredParts();
      if (!state.codexSelection || state.codexSelection.kind !== "part" || !list.includes(state.codexSelection.item)) {
        state.codexSelection = list[0] ? { kind: "part", item: list[0] } : null;
      }
    } else if (state.codexTab === "cores") {
      const c = coreById(state.codexCoreId) || DATA.cores[0];
      if (!state.codexSelection || (state.codexSelection.kind !== "core" && state.codexSelection.kind !== "coreNode")) {
        state.codexSelection = { kind: "core", item: c };
      }
    } else if (state.codexTab === "relics") {
      if (!state.codexSelection || state.codexSelection.kind !== "relic") {
        state.codexSelection = { kind: "relic", item: DATA.relics[0] };
      }
    } else if (state.codexTab === "maps") {
      const m = mapById(state.codexMapId) || DATA.maps[0];
      if (!state.codexSelection || state.codexSelection.kind !== "enemy" || state.codexSelection.extra.id !== m.id) {
        state.codexSelection = { kind: "enemy", item: m.enemies[m.enemies.length - 1], extra: m };
      }
    }
  }

  function renderCodex(root) {
    hideHoverTip();
    ensureCodexSelection();

    const tabs = [
      ["weapons", "武器"],
      ["parts", "配件"],
      ["cores", "核心"],
      ["relics", "圣遗物"],
      ["maps", "敌人与地图"]
    ];

    let leftHtml = "";

    if (state.codexTab === "weapons") {
      const filters = [
        ["ALL", "全部"], ["Melee", "挥砍"], ["Barrage", "弹幕"],
        ["Pierce", "穿刺"], ["Ground", "地面"], ["Orbit", "环绕"], ["Special", "其他"]
      ];
      const list = filteredWeapons();
      leftHtml = `
        <div class="filter-row">
          ${filters.map(([k, lbl]) => `<button class="filter-pill ${state.weaponFilter === k ? "active" : ""}" data-wfilter="${k}">${lbl}</button>`).join("")}
        </div>
        <div class="codex-grid scroll-area">
          ${list.map((w) => {
            const t = DATA.tiers[w.tier] || DATA.tiers.Normal;
            const sel = state.codexSelection && state.codexSelection.item === w ? "selected" : "";
            return `
              <div class="codex-tile ${sel}" data-pick-weapon="${w.id}" style="border-color:${t.edge}88">
                <img class="pixel-img" src="${ART + w.icon}" alt="${w.name}">
                <div class="codex-tile-name">${w.name}</div>
              </div>`;
          }).join("")}
        </div>`;
    } else if (state.codexTab === "parts") {
      const filters = [
        ["ALL", "全部"], ["Any", "通用"], ["Melee", "挥砍"],
        ["Barrage", "弹幕"], ["Pierce", "穿刺"], ["Ground", "地面"]
      ];
      const list = filteredParts();
      leftHtml = `
        <div class="filter-row">
          ${filters.map(([k, lbl]) => `<button class="filter-pill ${state.partFilter === k ? "active" : ""}" data-pfilter="${k}">${lbl}</button>`).join("")}
        </div>
        <div class="codex-grid cols-5 scroll-area">
          ${list.map((p) => {
            const t = DATA.tiers[p.rarity] || DATA.tiers.Normal;
            const sel = state.codexSelection && state.codexSelection.item === p ? "selected" : "";
            return `
              <div class="codex-tile compact ${sel}" data-pick-part="${p.id}" style="border-color:${t.edge}88">
                <img class="pixel-img" src="${ART + p.icon}" alt="${p.name}">
                <div class="codex-tile-name">${p.name}</div>
              </div>`;
          }).join("")}
        </div>`;
    } else if (state.codexTab === "cores") {
      const curCore = coreById(state.codexCoreId) || DATA.cores[0];
      leftHtml = `
        <div class="core-selector-row">
          ${DATA.cores.map((c) => {
            const sel = c.id === curCore.id ? "selected" : "";
            return `
              <div class="core-pick-card ${sel}" data-pick-core="${c.id}" style="border-color:${c.color}88">
                <img class="pixel-img" src="${ART + c.icon}" alt="${c.name}">
                <div>
                  <div style="font-size:21px;color:#fff">${c.faculty}·${c.short}</div>
                  <div style="font-size:15px;color:${c.color}">${c.name}</div>
                </div>
              </div>`;
          }).join("")}
        </div>
        <div class="branch-matrix scroll-area">
          ${curCore.branches.map((b, bIdx) => `
            <div class="branch-card">
              <div class="branch-head">
                <span class="branch-name" style="color:${curCore.color}">${b.name}</span>
                <span class="branch-tag">${b.tag}</span>
              </div>
              ${b.nodes.map((n, nIdx) => {
                const isSel = state.codexSelection && state.codexSelection.kind === "coreNode" && state.codexSelection.item.node.id === n.id;
                return `
                  <button class="branch-node-btn ${isSel ? "selected" : ""}" data-pick-node="${bIdx}:${nIdx}">
                    <div class="bn-top">
                      <span>${n.name}</span>
                      <span style="color:#ffd479;font-size:16px">${n.ranks[0]} → ${n.ranks[1]}</span>
                    </div>
                  </button>`;
              }).join("")}
            </div>
          `).join("")}
        </div>`;
    } else if (state.codexTab === "relics") {
      leftHtml = `
        <div class="codex-grid cols-3 scroll-area">
          ${DATA.relics.map((r) => {
            const sel = state.codexSelection && state.codexSelection.item === r ? "selected" : "";
            return `
              <div class="codex-tile ${sel}" data-pick-relic="${r.id}" style="height:208px;border-color:rgba(255,204,89,0.55)">
                <img class="pixel-img" style="width:104px;height:104px" src="${ART + r.icon}" alt="${r.name}">
                <div class="codex-tile-name" style="color:#ffe8a8;font-size:21px">${r.name}</div>
              </div>`;
          }).join("")}
        </div>`;
    } else if (state.codexTab === "maps") {
      const m = mapById(state.codexMapId) || DATA.maps[0];
      const rankCol = { Normal: "#9eb2cc", Elite: "#bd85ff", Boss: "#ff6b57" };
      leftHtml = `
        <div class="filter-row">
          ${DATA.maps.map((mp) => `<button class="filter-pill ${mp.id === m.id ? "active" : ""}" data-pick-map="${mp.id}">${mp.name}</button>`).join("")}
        </div>
        <div class="map-info-banner">
          <img class="map-thumb" src="${ART + m.bg}" alt="${m.name}">
          <div class="map-meta">
            <div class="map-meta-head">
              <span class="map-meta-name">${m.name}</span>
              <span class="map-meta-tier">${m.tier}</span>
            </div>
            <div class="map-meta-line">${m.mechanic}</div>
            <div class="map-meta-boss">${m.bossTrigger}</div>
          </div>
        </div>
        <div class="codex-grid cols-3 scroll-area">
          ${m.enemies.map((e) => {
            const col = rankCol[e.rank];
            const sel = state.codexSelection && state.codexSelection.item === e ? "selected" : "";
            return `
              <div class="codex-tile ${sel}" data-pick-enemy="${e.id}" style="height:178px;border-color:${col}88">
                <img class="pixel-img" style="width:96px;height:96px" src="${ART + e.icon}" alt="${e.name}">
                <div class="codex-tile-name">${e.name}</div>
              </div>`;
          }).join("")}
        </div>`;
    }

    root.innerHTML = `
      <div class="modal-mask">
        <div class="glass-window">
          <div class="win-header">
            <div class="win-title">图鉴</div>
            <div class="codex-tabs">
              ${tabs.map(([k, lbl]) => `<button class="tab-link ${state.codexTab === k ? "active" : ""}" data-ctab="${k}">${lbl}</button>`).join("")}
              <button class="ugui-btn" id="codex-back" style="margin-left:16px">返回</button>
            </div>
          </div>

          <div class="codex-body">
            <div class="sub-box codex-left">${leftHtml}</div>
            <div class="codex-right" id="codex-right">${buildDetailCardHtml(state.codexSelection)}</div>
          </div>
        </div>
      </div>
    `;

    document.getElementById("codex-back").onclick = () => switchView("menu");

    root.querySelectorAll("[data-ctab]").forEach((btn) => {
      btn.onclick = () => { state.codexTab = btn.dataset.ctab; state.codexSelection = null; render(); };
    });
    root.querySelectorAll("[data-wfilter]").forEach((btn) => {
      btn.onclick = () => { state.weaponFilter = btn.dataset.wfilter; state.codexSelection = null; render(); };
    });
    root.querySelectorAll("[data-pfilter]").forEach((btn) => {
      btn.onclick = () => { state.partFilter = btn.dataset.pfilter; state.codexSelection = null; render(); };
    });
    root.querySelectorAll("[data-pick-weapon]").forEach((el) => {
      el.onclick = () => selectCodex({ kind: "weapon", item: weaponById(el.dataset.pickWeapon) });
    });
    root.querySelectorAll("[data-pick-part]").forEach((el) => {
      el.onclick = () => selectCodex({ kind: "part", item: partById(el.dataset.pickPart) });
    });
    root.querySelectorAll("[data-pick-core]").forEach((el) => {
      el.onclick = () => {
        state.codexCoreId = el.dataset.pickCore;
        state.codexSelection = { kind: "core", item: coreById(state.codexCoreId) };
        render();
        pulseCard();
      };
    });
    root.querySelectorAll("[data-pick-node]").forEach((el) => {
      el.onclick = () => {
        const [bIdx, nIdx] = el.dataset.pickNode.split(":").map(Number);
        const c = coreById(state.codexCoreId);
        selectCodex({ kind: "coreNode", item: { core: c, branch: c.branches[bIdx], node: c.branches[bIdx].nodes[nIdx] } });
      };
    });
    root.querySelectorAll("[data-pick-relic]").forEach((el) => {
      el.onclick = () => selectCodex({ kind: "relic", item: relicById(el.dataset.pickRelic) });
    });
    root.querySelectorAll("[data-pick-map]").forEach((el) => {
      el.onclick = () => { state.codexMapId = el.dataset.pickMap; state.bgMapId = state.codexMapId; state.codexSelection = null; render(); };
    });
    root.querySelectorAll("[data-pick-enemy]").forEach((el) => {
      el.onclick = () => {
        const m = mapById(state.codexMapId);
        selectCodex({ kind: "enemy", item: m.enemies.find((x) => x.id === el.dataset.pickEnemy), extra: m });
      };
    });
  }

  function selectCodex(sel) {
    state.codexSelection = sel;
    render();
    pulseCard();
  }

  function pulseCard() {
    const card = document.getElementById("codex-detail-card");
    if (!card) return;
    card.classList.add("pop");
    setTimeout(() => card.classList.remove("pop"), 130);
  }

  // ══════════════════════════════════════════════════
  //  3. 主菜单 + 设置 + 关于
  // ══════════════════════════════════════════════════
  function renderMenu(root) {
    hideHoverTip();
    let modalHtml = "";

    if (state.menuModal === "about") {
      modalHtml = `
        <div class="modal-mask">
          <div class="small-dialog">
            <div class="dialog-title">关于</div>
            <div class="dialog-body">
              <div>CampusSurvivors · MIT License</div>
              <div style="margin-top:8px;color:#9fd4ff">WASD 移动 · Tab / B 背包 · P / Esc 暂停 · 1 / 2 / 3 选卡</div>
              <div class="gh-url-box">https://github.com/gentorial/CampusSurvivors</div>
            </div>
            <div class="dialog-footer">
              <button class="ugui-btn active" id="btn-open-gh">GitHub ↗</button>
              <button class="ugui-btn" id="btn-open-issues">反馈 ↗</button>
              <button class="ugui-btn" id="btn-close-dialog">返回</button>
            </div>
          </div>
        </div>`;
    } else if (state.menuModal === "settings") {
      modalHtml = `
        <div class="modal-mask">
          <div class="small-dialog">
            <div class="dialog-title">设置</div>
            <div class="dialog-body">
              <div class="dialog-row">
                <span>音量 · <b>${Math.round(state.volume * 100)}%</b></span>
                <div style="display:flex;gap:12px">
                  <button class="ugui-btn" id="btn-vol-down">−</button>
                  <button class="ugui-btn" id="btn-vol-up">+</button>
                </div>
              </div>
              <div class="dialog-row">
                <span>显示帧率</span>
                <button class="ugui-btn ${state.showFps ? "active" : ""}" id="btn-fps">${state.showFps ? "开" : "关"}</button>
              </div>
              ${state.githubMode === "settings" ? `
                <div class="dialog-row">
                  <span>开源仓库</span>
                  <button class="ugui-btn active" id="btn-open-gh">GitHub ↗</button>
                </div>` : ""}
            </div>
            <div class="dialog-footer">
              <button class="ugui-btn" id="btn-close-dialog">返回</button>
            </div>
          </div>
        </div>`;
    }

    root.innerHTML = `
      <div class="menu-screen">
        <div class="menu-vignette"></div>
        <img class="menu-title-art" src="${ART}Art/UI/title_ustc.png" alt="妮可幸存者">

        <button class="menu-btn menu-btn-settings" id="m-settings">设置</button>

        ${state.githubMode === "corner"
          ? `<button class="menu-btn menu-btn-about" id="m-about">关于</button>`
          : ""}

        <div class="menu-right-col">
          <button class="menu-btn menu-btn-main" id="m-start">开始游戏</button>
          <button class="menu-btn menu-btn-main" id="m-codex">图鉴</button>
          <button class="menu-btn menu-btn-main" id="m-quit">退出游戏</button>
        </div>

        ${modalHtml}
      </div>
    `;

    document.getElementById("m-settings").onclick = () => { state.menuModal = "settings"; render(); };
    document.getElementById("m-start").onclick = () => switchView("backpack");
    document.getElementById("m-codex").onclick = () => switchView("codex");
    document.getElementById("m-quit").onclick = () => showToast("网页版可直接关闭浏览器标签页");

    const aboutBtn = document.getElementById("m-about");
    if (aboutBtn) aboutBtn.onclick = () => { state.menuModal = "about"; render(); };

    const closeBtn = document.getElementById("btn-close-dialog");
    if (closeBtn) closeBtn.onclick = () => { state.menuModal = null; render(); };

    const ghBtn = document.getElementById("btn-open-gh");
    if (ghBtn) ghBtn.onclick = () => {
      window.open("https://github.com/gentorial/CampusSurvivors", "_blank", "noopener");
    };

    const issuesBtn = document.getElementById("btn-open-issues");
    if (issuesBtn) issuesBtn.onclick = () => {
      window.open("https://github.com/gentorial/CampusSurvivors/issues", "_blank", "noopener");
    };

    const volDown = document.getElementById("btn-vol-down");
    if (volDown) volDown.onclick = () => { state.volume = Math.max(0, +(state.volume - 0.1).toFixed(1)); render(); };

    const volUp = document.getElementById("btn-vol-up");
    if (volUp) volUp.onclick = () => { state.volume = Math.min(1, +(state.volume + 0.1).toFixed(1)); render(); };

    const fpsBtn = document.getElementById("btn-fps");
    if (fpsBtn) fpsBtn.onclick = () => { state.showFps = !state.showFps; render(); };
  }

  function switchView(v) {
    state.view = v;
    state.menuModal = null;
    render();
  }

  function render() {
    renderProtoBar();
    const root = document.getElementById("ui-layer");
    if (state.view === "backpack") renderBackpack(root);
    else if (state.view === "codex") renderCodex(root);
    else renderMenu(root);
  }

  window.addEventListener("DOMContentLoaded", () => {
    document.querySelectorAll("[data-view]").forEach((btn) => {
      btn.onclick = () => switchView(btn.dataset.view);
    });
    document.querySelectorAll("[data-preset]").forEach((btn) => {
      btn.onclick = () => {
        state.preset = btn.dataset.preset;
        state.bpSelectedCoreIdx = 0;
        render();
      };
    });
    document.querySelectorAll("[data-ghmode]").forEach((btn) => {
      btn.onclick = () => {
        state.githubMode = btn.dataset.ghmode;
        state.menuModal = null;
        render();
      };
    });

    const bgSel = document.getElementById("bg-select");
    DATA.maps.forEach((m) => {
      const opt = document.createElement("option");
      opt.value = m.id;
      opt.textContent = `背景：${m.name}`;
      bgSel.appendChild(opt);
    });
    bgSel.onchange = () => { state.bgMapId = bgSel.value; renderProtoBar(); };

    document.getElementById("btn-grid").onclick = () => {
      state.showGrid = !state.showGrid;
      renderProtoBar();
    };

    window.addEventListener("keydown", (e) => {
      if (e.key === "Escape") {
        if (state.menuModal) { state.menuModal = null; render(); }
        else if (state.view !== "menu") switchView("menu");
      } else if (e.key === "b" || e.key === "B" || e.key === "i" || e.key === "I") {
        switchView("backpack");
      }
    });

    window.addEventListener("resize", fitStage);
    fitStage();
    render();
  });
})();
