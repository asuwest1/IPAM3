const fs = require('fs');
const path = require('path');
const base = require('@playwright/test');

const PASSWORD = 'e2e correct horse battery';
const GROUPS = {
  admin: 'CORP\\IPAM-Admins',
  editor: 'CORP\\IPAM-Editors',
  viewer: 'CORP\\IPAM-Viewers',
};

// Serve Bootstrap from node_modules, so the tests do not need internet access.
async function serveBootstrap(context) {
  await context.route('https://cdn.jsdelivr.net/npm/**', (route) => {
    const file = new URL(route.request().url()).pathname.replace(/^\/npm\//, '').replace(/@[\d.]+/, '');
    const full = path.join(__dirname, 'node_modules', file);
    return fs.existsSync(full) ? route.fulfill({ path: full }) : route.abort();
  });
}

const test = base.test.extend({
  context: async ({ context }, use) => {
    await serveBootstrap(context);
    await use(context);
  },

  /** as('viewer') opens a page for a domain user in that group; as(null) for one in no IPAM group. */
  as: async ({ browser }, use) => {
    const contexts = [];
    await use(async (role) => {
      const groups = role === null ? 'CORP\\Domain Users' : GROUPS[role] || role;
      const context = await browser.newContext({ extraHTTPHeaders: { 'X-Groups': groups } });
      contexts.push(context);
      await serveBootstrap(context);
      return context.newPage();
    });
    for (const context of contexts) await context.close();
  },

  admin: async ({ as }, use) => use(await as('admin')),
});

async function signIn(page, password = PASSWORD) {
  await page.getByLabel('User name').fill('superadmin');
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Sign in' }).click();
}

async function createVlan(page, { name, cidr, description = '', tags = '' }) {
  await page.goto('/Vlans/Create');
  await page.getByLabel('VLAN Name').fill(name);
  await page.getByLabel('CIDR').fill(cidr);
  await page.getByLabel('Description').fill(description);
  await page.getByLabel('Tags').fill(tags);
  await page.getByRole('button', { name: 'Create VLAN' }).click();
}

async function assign(page, address, device, notes = '') {
  await page.goto('/IpAddresses/Assign');
  await page.getByLabel('IP Address').fill(address);
  await page.getByLabel('Device / Server Name').fill(device);
  await page.getByLabel('Notes').fill(notes);
  await page.getByRole('button', { name: 'Assign IP' }).click();
}

/** The table row that has a cell with exactly this text. */
function row(page, text) {
  return page.getByRole('row').filter({ has: page.getByRole('cell', { name: text, exact: true }) });
}

module.exports = { test, expect: base.expect, GROUPS, signIn, createVlan, assign, row };
