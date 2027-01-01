const { test, expect, GROUPS } = require('../helpers');

async function save(page, groups) {
  await page.goto('/Access');
  for (const [label, group] of Object.entries(groups)) await page.getByLabel(`${label} group`).fill(group);
  await page.getByRole('button', { name: 'Save' }).click();
}

test('an admin moves viewing rights to another group and back', async ({ admin, as }) => {
  const oldViewer = await as('viewer');
  const newViewer = await as('CORP\\New-Viewers');
  expect((await newViewer.goto('/')).status()).toBe(403);

  await save(admin, { Viewer: 'CORP\\New-Viewers' });
  await expect(admin.getByText('Access groups saved.')).toBeVisible();
  await expect(admin.getByText(/Last changed .* by CORP\\someone/)).toBeVisible();
  expect((await newViewer.goto('/')).status()).toBe(200);
  expect((await oldViewer.goto('/')).status()).toBe(403);

  await save(admin, { Viewer: GROUPS.viewer });
  expect((await oldViewer.goto('/')).status()).toBe(200);
});

test('bad group changes are refused', async ({ admin }) => {
  await save(admin, { Viewer: 'No-Domain' });
  await expect(admin.getByText('Write the group as DOMAIN\\Group or as a SID.')).toBeVisible();
  await save(admin, { Viewer: 'OTHER\\Missing' });
  await expect(admin.getByText('This group was not found in Active Directory.')).toBeVisible();
  await save(admin, { Admin: 'CORP\\Someone-Else' });
  await expect(admin.getByText('you would lose your own admin access')).toBeVisible();
});

test('viewers and editors see the groups but cannot change them', async ({ as }) => {
  for (const role of ['viewer', 'editor']) {
    const page = await as(role);
    await page.goto('/Access');
    await expect(page.getByLabel('Admin group')).toHaveValue(GROUPS.admin);
    await expect(page.getByLabel('Admin group')).toBeDisabled();
    await expect(page.getByRole('button', { name: 'Save' })).toHaveCount(0);
  }
});
