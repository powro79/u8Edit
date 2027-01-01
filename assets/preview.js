"use strict";
const main = document.querySelector("main");
const escapeText = text => { const node = document.createElement("span"); node.textContent = text; return node.innerHTML; };
marked.use({gfm: true, renderer: {
  html: token => escapeText(token.text),
  image: token => {
    const node = document.createElement("span");
    node.className = "local-image";
    node.dataset.path = token.href;
    node.textContent = token.text || token.href;
    return node.outerHTML;
  }
}});
let imageReply;
let mermaidReady;
function loadMermaid(messages) {
  if (!mermaidReady) mermaidReady = new Promise((resolve, reject) => {
    const script = document.createElement("script");
    script.src = "mermaid.min.js";
    script.onload = () => {
      try {
        mermaid.initialize({startOnLoad:false, securityLevel:"strict", suppressErrorRendering:true,
          htmlLabels:false, flowchart:{htmlLabels:false}, maxTextSize:100000, maxEdges:750});
        resolve();
      } catch (error) { reject(error); }
    };
    script.onerror = () => reject(new Error(messages.load));
    document.head.append(script);
  });
  return mermaidReady;
}
async function render(message) {
  const {messages} = message;
  const clean = DOMPurify.sanitize(marked.parse(message.text), {USE_PROFILES:{html:true},
    FORBID_TAGS:["style","img","audio","video","source","form","button","textarea","select","iframe"],
    FORBID_ATTR:["id","name","style","src","srcset","action","formaction","target"]});
  main.innerHTML = clean;
  const placeholders = Array.from(main.querySelectorAll("span.local-image"));
  if (placeholders.length) {
    const response = new Promise(resolve => { imageReply = resolve; });
    chrome.webview.postMessage({id:message.id, paths:[...new Set(placeholders.map(n => n.dataset.path))]});
    const images = await response;
    await Promise.all(placeholders.map(async n => {
      const src = Object.hasOwn(images, n.dataset.path) && images[n.dataset.path];
      if (!src) return;
      const img = new Image();
      img.alt = n.textContent;
      img.src = src;
      try { await img.decode(); n.replaceWith(img); } catch { /* Retain the alternative text. */ }
    }));
  }
  let index = 0;
  for (const code of main.querySelectorAll("pre > code.language-mermaid")) {
    const figure = document.createElement("figure");
    const source = code.textContent;
    code.parentElement.replaceWith(figure);
    try {
      if (/^\s*---|%%\s*\{|^\s*(click|link|links)\s/im.test(source))
        throw new Error(messages.disabled);
      await loadMermaid(messages);
      const {svg} = await mermaid.render("diagram" + (++index), source);
      figure.innerHTML = DOMPurify.sanitize(svg, {USE_PROFILES:{svg:true,svgFilters:true,html:true},
        ADD_TAGS:["foreignObject"], FORBID_TAGS:["script","iframe","image","animate","animateTransform","set","form","object","embed"]});
      figure.querySelectorAll("a").forEach(a => a.replaceWith(...a.childNodes));
      figure.querySelectorAll("[href],[*|href]").forEach(n => {
        for (const a of Array.from(n.attributes)) if (a.localName === "href" && !a.value.startsWith("#")) n.removeAttributeNode(a);
      });
    } catch (error) {
      figure.className = "diagram-error";
      figure.lang = messages.language;
      figure.dir = messages.rtl ? "rtl" : "ltr";
      figure.textContent = messages.diagram + ": " + (error.message || messages.invalid);
    }
  }
  main.querySelectorAll("input").forEach(input => {input.disabled = true;});
  return {html:main.innerHTML, plain:main.innerText};
}
document.addEventListener("click", e => { if (e.target.closest("a")) e.preventDefault(); });
chrome.webview.addEventListener("message", async ({data}) => {
  if (typeof data.dark === "boolean") {
    document.documentElement.classList.toggle("dark", data.dark);
    const style = document.documentElement.style;
    for (const role of ["paper", "ink", "surface", "line", "muted", "link"]) {
      if (data.colours) style.setProperty("--" + role, "#" + data.colours[role].toString(16).padStart(6, "0"));
      else style.removeProperty("--" + role);
    }
    return;
  }
  if (data.images) {
    if (imageReply) imageReply(data.images);
    imageReply = undefined;
    return;
  }
  try { const result = await render(data); chrome.webview.postMessage({id:data.id, ...result}); }
  catch (e) { chrome.webview.postMessage({id:data.id,error:String(e.message || e)}); }
});
chrome.webview.postMessage({ready:true});
