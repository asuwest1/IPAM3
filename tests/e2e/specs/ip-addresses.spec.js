const { test, expect, createVlan, assign, row } = require('../helpers');

test('assign a free address from its VLAN, filter for it, then release it', async ({ admin }) => {
  await createVlan(admin, { name: 'Assigning', cidr: '10.20.0.0/28' });
  await row(admin, '10.20.0.3').getByRole('link', { name: 'Assign' }).click();
  await expect(admin.getByLabel('IP Address')).toHaveValue('10.20.0.3');
  await admin.getByLabel('Device / Server Name').fill('firewall-01');
  await admin.getByRole('button', { name: 'Assign IP' }).click();

  await expect(admin.getByText("IP 10.20.0.3 manually assigned to 'firewall-01'.")).toBeVisible();
  await expect(row(admin, '10.20.0.3')).toContainText('ManuallyAssigned');

  await admin.getByRole('combobox').selectOption('ManuallyAssigned');
  await expect(row(admin, '10.20.0.3')).toBeVisible();
  await expect(row(admin, '10.20.0.4')).toHaveCount(0);
  await admin.getByRole('link', { name: 'Clear' }).click();

  admin.once('dialog', (dialog) => dialog.accept());
  await row(admin, '10.20.0.3').getByRole('button', { name: 'Release' }).click();
  await expect(admin.getByText('IP 10.20.0.3 released.')).toBeVisible();
  await expect(row(admin, '10.20.0.3')).toContainText('Available');
});

test('edit an assignment without changing its address', async ({ admin }) => {
  await createVlan(admin, { name: 'Editing', cidr: '10.21.0.0/28' });
  await assign(admin, '10.21.0.5', 'old-name', 'keep these notes');
  await row(admin, '10.21.0.5').getByRole('link', { name: 'Edit', exact: true }).click();

  await expect(admin.getByLabel('IP Address')).not.toBeEditable();
  await expect(admin.getByLabel('Notes')).toHaveValue('keep these notes');
  await admin.getByLabel('Device / Server Name').fill('new-name');
  await admin.getByRole('button', { name: 'Assign IP' }).click();

  await expect(row(admin, '10.21.0.5')).toContainText('new-name');
  await expect(row(admin, '10.21.0.5')).toContainText('keep these notes');
});

test('refuse addresses that are not valid or not in any VLAN', async ({ admin }) => {
  await assign(admin, 'banana', 'x');
  await expect(admin.getByText('Must be a valid IPv4 address')).toBeVisible();
  await assign(admin, '10.999.0.1', 'x');
  await expect(admin.getByText('Invalid IP address format.')).toBeVisible();
  await assign(admin, '172.31.255.1', 'x');
  await expect(admin.getByText('This IP does not belong to any configured VLAN.')).toBeVisible();
});

test('search recorded addresses by address and device', async ({ admin }) => {
  await createVlan(admin, { name: 'Searching', cidr: '10.22.0.0/28' });
  await assign(admin, '10.22.0.1', 'printer-alpha');
  await assign(admin, '10.22.0.2', 'printer-beta');

  for (const text of ['printer-alpha', '10.22.0.1']) {
    await admin.goto('/IpAddresses');
    await admin.getByPlaceholder('IP or device name').fill(text);
    await admin.getByRole('button', { name: 'Filter' }).click();
    await expect(row(admin, '10.22.0.1')).toBeVisible();
    await expect(row(admin, '10.22.0.2')).toHaveCount(0);
  }
});

test('the dashboard counts new VLANs and assignments', async ({ admin }) => {
  const card = async (title) => Number(
    (await admin.locator('.card-body', { has: admin.getByText(title, { exact: true }) }).getByRole('heading', { level: 2 })
      .innerText()).replace(/\D/g, ''));
  await admin.goto('/');
  const before = { total: await card('Total IPs'), free: await card('Available'), used: await card('Assigned') };

  await createVlan(admin, { name: 'Counting', cidr: '10.23.0.0/28' });
  await assign(admin, '10.23.0.1', 'counted');

  await admin.goto('/');
  expect(await card('Total IPs')).toBe(before.total + 14);
  expect(await card('Available')).toBe(before.free + 13);
  expect(await card('Assigned')).toBe(before.used + 1);
  await expect(row(admin, 'Counting')).toBeVisible();
});
