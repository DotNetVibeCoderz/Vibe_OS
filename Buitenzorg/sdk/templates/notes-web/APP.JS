// One note = { id, title, body, at }. The whole list is one JSON value in
// localStorage, which belongs to this app and survives a restart.
const $ = (id) => document.getElementById(id);
const when = new Intl.DateTimeFormat("id-ID", { dateStyle: "medium", timeStyle: "short" });

let notes = JSON.parse(localStorage.getItem("notes") ?? "[]");
let editing = null; // the note in the editor, null = a new one

function keep() {
  localStorage.setItem("notes", JSON.stringify(notes));
  render();
}

function render() {
  const words = $("search").value.trim().toLowerCase();
  const found = notes
    .filter((n) => `${n.title}\n${n.body}`.toLowerCase().includes(words))
    .sort((a, b) => b.at - a.at);
  $("list").replaceChildren(...found.map(card));
  $("state").textContent = words ? `${found.length} dari ${notes.length} catatan` : `${notes.length} catatan`;
}

function card(note) {
  const it = $("note").content.cloneNode(true);
  it.querySelector("h2").textContent = note.title || "Tanpa judul";
  it.querySelector("p").textContent = note.body;
  it.querySelector("time").textContent = when.format(note.at);
  it.querySelector("article").dataset.id = note.id;
  return it;
}

function edit(note) {
  editing = note;
  $("title").value = note?.title ?? "";
  $("body").value = note?.body ?? "";
  $("save").textContent = note ? "Simpan perubahan" : "Simpan";
  $("cancel").hidden = !note;
  $("title").focus();
}

$("editor").addEventListener("submit", (e) => {
  e.preventDefault();
  const title = $("title").value.trim(), body = $("body").value.trim();
  if (!title && !body) return;
  if (editing) Object.assign(editing, { title, body, at: Date.now() });
  else notes.push({ id: Date.now(), title, body, at: Date.now() });
  keep();
  edit(null);
});

$("list").addEventListener("click", (e) => {
  const what = e.target.dataset.do;
  if (!what) return;
  const note = notes.find((n) => n.id === Number(e.target.closest("article").dataset.id));
  if (what === "edit") return edit(note);
  notes = notes.filter((n) => n !== note);
  if (editing === note) edit(null);
  keep();
});

$("cancel").addEventListener("click", () => edit(null));
$("search").addEventListener("input", render);
render();
