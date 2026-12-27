// The number stays: localStorage belongs to this app and survives a restart.
const count = document.getElementById("count");
let waterings = Number(localStorage.getItem("waterings") ?? 0);

function show() {
  count.textContent = waterings;
  localStorage.setItem("waterings", waterings);
}

document.getElementById("water").addEventListener("click", () => {
  waterings += 1;
  show();
});

document.getElementById("reset").addEventListener("click", () => {
  waterings = 0;
  show();
});

show();
