const { test, expect, createVlan, assign, row } = require('../helpers');

const SCREENS = ['/', '/Vlans', '/IpAddresses', '/Import', '/Access'];

test.beforeEach(async ({ admin }) => {
  await admin.goto('/Vlans');
  if (!(await row(admin, 'Roles').count())) await createVlan(admin, { name: 'Roles', cidr: '10.50.0.0/28' });
  await admin.goto('/Vlans');
  await admin.getByRole('link', { name: 'Roles', exact: true }).click();
});

test('a viewer sees every screen and no way to change anything', async ({ as, admin }) => {
  const details = admin.url();
  const page = await as('viewer');
  for (const url of [...SCREENS, details]) {
    expect((await page.goto(url)).status(), url).toBe(200);
    await expect(page.getByRole('link', { name: /^(Add VLAN|Manual Assign|Assign IP|Assign|Edit)$/ })).toHaveCount(0);
    await expect(page.getByRole('button', { name: /^(Delete|Release|Import|Save)$/ })).toHaveCount(0);
  }
  for (const url of ['/Vlans/Create', '/IpAddresses/Assign', details.replace('Details', 'Edit')])
    expect((await page.goto(url)).status(), url).toBe(403);
});

test('an editor adds VLANs and adds and edits assignments, but nothing more', async ({ as }) => {
  const page = await as('editor');
  await createVlan(page, { name: 'By editor', cidr: '10.61.0.0/28' });
  const details = page.url();
  await expect(page.getByText("VLAN 'By editor' created successfully.")).toBeVisible();

  await assign(page, '10.61.0.1', 'added');
  await row(page, '10.61.0.1').getByRole('link', { name: 'Edit', exact: true }).click();
  await page.getByLabel('Device / Server Name').fill('edited');
  await page.getByRole('button', { name: 'Assign IP' }).click();
  await expect(row(page, '10.61.0.1')).toContainText('edited');

  for (const url of [...SCREENS, details]) {
    expect((await page.goto(url)).status(), url).toBe(200);
    await expect(page.getByRole('button', { name: /^(Delete|Release|Import|Save)$/ })).toHaveCount(0);
  }
  expect((await page.goto(details.replace('Details', 'Edit'))).status()).toBe(403);
});

test('an admin has every button', async ({ admin }) => {
  await admin.goto('/Vlans');
  await expect(row(admin, 'Roles').getByRole('link', { name: 'Edit', exact: true })).toBeVisible();
  await expect(row(admin, 'Roles').getByRole('button', { name: 'Delete' })).toBeVisible();
  await admin.goto('/Import');
  await expect(admin.getByRole('button', { name: 'Import' })).toBeVisible();
  await admin.goto('/Access');
  await expect(admin.getByRole('button', { name: 'Save' })).toBeVisible();
});

test('a domain user in no IPAM group is refused', async ({ as }) => {
  const page = await as(null);
  for (const url of SCREENS) expect((await page.goto(url)).status(), url).toBe(403);
  await expect(page.getByText('Ask an administrator to check your IPAM security group.')).toBeVisible();
});
