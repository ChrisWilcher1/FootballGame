#!/usr/bin/env node
/* Puts the engine and both settings files into page/template.html, so economy-simulator.html opens on its own. */
const fs = require('fs'), path = require('path'), read = f => fs.readFileSync(path.join(__dirname, f), 'utf8');
const json = f => JSON.stringify(JSON.parse(read(f)));
const html = read('page/template.html')
  .replace('/*ENGINE*/', () => read('economy.js'))
  .replace('/*FRAMEWORK*/', () => json('settings/framework.json'))
  .replace('/*RECOMMENDED*/', () => json('settings/recommended.json'));
fs.writeFileSync(path.join(__dirname, 'economy-simulator.html'), html);
console.log('economy-simulator.html written');
