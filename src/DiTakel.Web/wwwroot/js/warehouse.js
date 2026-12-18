// Warehouse pages: the whole table row opens the order, like the prototype. Local file only (CSP script-src 'self').
document.addEventListener('click', e => {
  const row = e.target.closest('tr.row[data-href]');
  if (row && !e.target.closest('a,button,input,select,form')) location.href = row.dataset.href;
});
document.addEventListener('keydown', e => {
  const row = e.target.closest && e.target.closest('tr.row[data-href]');
  if (row && e.key === 'Enter') location.href = row.dataset.href;
});
