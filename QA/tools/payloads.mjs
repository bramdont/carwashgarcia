// Genera qality/payloads.jsonl: una línea por caso con el resumen, la descripción, las etiquetas y la épica para Jira/QAlity.
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
const raiz = fileURLToPath(new URL('..', import.meta.url));
const casos = JSON.parse(readFileSync(raiz + 'qality/casos.json', 'utf8'));
const lineas = casos.map(c => {
  const ca = c.criterios.length ? c.criterios.join(' ') : (c.tags.includes('codigo-fuente') ? 'código fuente' : 'permisos');
  const gherkin = [c.antecedentes, c.gherkin.replace(/^[ \t]+/gm, m => m.slice(2))].filter(Boolean).join('\n\n');
  return {
    id: c.id, historia: c.historia, epica: c.epicaJira,
    summary: `${c.id} · ${c.hu} ${ca} · ${c.titulo}`.slice(0, 250),
    labels: ['qa-bdd', c.epica, `ciclo-${c.epica}`, c.hu, c.estado, ...(c.tags.includes('regression') ? ['regression'] : [])],
    description: `**Cubre:** ${c.hu} (${c.historia}) · ${ca} · Épica ${c.epica} (${c.epicaJira})\n**Automatización:** ${c.estado} · **Ciclo:** ${c.epica}\n**Fuente BDD:** QA/${c.archivo}\n\n\`\`\`gherkin\n${gherkin}\n\`\`\``,
  };
});
writeFileSync(raiz + 'qality/payloads.jsonl', lineas.map(l => JSON.stringify(l)).join('\n') + '\n');
console.log(lineas.length, 'payloads; descripción media', Math.round(lineas.reduce((n, l) => n + l.description.length, 0) / lineas.length), 'caracteres');
