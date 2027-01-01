const { test, expect, createVlan, row } = require('../helpers');

test('create a VLAN and list its addresses', async ({ admin }) => {
  await createVlan(admin, { name: 'Create me', cidr: '10.10.0.0/24', description: 'For tests', tags: 'prod, web' });

  await expect(admin.getByText("VLAN 'Create me' created successfully.")).toBeVisible();
  await expect(admin.getByText('For tests')).toBeVisible();
  await expect(admin.getByText('prod', { exact: true })).toBeVisible();
  await expect(admin.getByRole('heading', { name: '254' }).first()).toBeVisible();
  await expect(row(admin, '10.10.0.1')).toContainText('Available');
  await expect(row(admin, '10.10.0.0')).toHaveCount(0);

  await admin.getByRole('link', { name: '6', exact: true }).click();
  await expect(row(admin, '10.10.0.254')).toBeVisible();

  await admin.goto('/Vlans');
  await expect(row(admin, 'Create me')).toContainText('10.10.0.0/24');
});

for (const [why, name, cidr, message] of [
  ['a missing name', '', '10.11.0.0/24', 'field is required'],
  ['text that is not a CIDR', 'Bad', 'banana', 'CIDR'],
  ['an address outside the IPv4 range', 'Bad', '10.300.0.0/24', 'Invalid CIDR notation.'],
  ['a block that is too large', 'Bad', '10.0.0.0/8', 'CIDR prefix must be between /12 and /32.'],
]) {
  test(`refuse a VLAN with ${why}`, async ({ admin }) => {
    await createVlan(admin, { name, cidr });
    await expect(admin.locator('.field-validation-error').first()).toContainText(message);
    await admin.goto('/Vlans');
    await expect(admin.getByText(cidr, { exact: true })).toHaveCount(0);
  });
}

test('refuse a CIDR that is already used', async ({ admin }) => {
  await createVlan(admin, { name: 'First', cidr: '10.12.0.0/24' });
  await createVlan(admin, { name: 'Second', cidr: '10.12.0.0/24' });
  await expect(admin.getByText('This CIDR already exists.')).toBeVisible();
});

test('edit a VLAN', async ({ admin }) => {
  await createVlan(admin, { name: 'Before', cidr: '10.13.0.0/29', tags: 'old' });
  await admin.goto('/Vlans');
  await row(admin, 'Before').getByRole('link', { name: 'Edit', exact: true }).click();
  await expect(admin.getByLabel('Tags')).toHaveValue('old');

  await admin.getByLabel('VLAN Name').fill('After');
  await admin.getByLabel('Tags').fill('new');
  await admin.getByRole('button', { name: 'Save Changes' }).click();

  await expect(admin.getByText("VLAN 'After' updated successfully.")).toBeVisible();
  await expect(admin.getByText('new', { exact: true })).toBeVisible();
  await expect(admin.getByText('old', { exact: true })).toHaveCount(0);
});

test('delete a VLAN only after confirming', async ({ admin }) => {
  await createVlan(admin, { name: 'Delete me', cidr: '10.14.0.0/29' });
  await admin.goto('/Vlans');
  const remove = row(admin, 'Delete me').getByRole('button', { name: 'Delete' });

  admin.once('dialog', (dialog) => dialog.dismiss());
  await remove.click();
  await admin.reload();
  await expect(row(admin, 'Delete me')).toBeVisible();

  admin.once('dialog', (dialog) => dialog.accept());
  await remove.click();
  await expect(admin.getByText("VLAN 'Delete me' deleted.")).toBeVisible();
  await expect(row(admin, 'Delete me')).toHaveCount(0);
});
