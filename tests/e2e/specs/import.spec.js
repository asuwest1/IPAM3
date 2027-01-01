const path = require('path');
const { test, expect, createVlan, assign, row } = require('../helpers');

async function upload(page, file) {
  await page.goto('/Import');
  await page.locator('input[type=file]').setInputFiles(file);
  await page.getByRole('button', { name: 'Import' }).click();
}
const fixture = (name) => path.join(__dirname, '../fixtures', name);

// The workbooks hold five VMs: two in the VLAN, one powered off, one whose address is
// assigned by hand, and one outside every VLAN. In the later one, vm-web has a new name.
test('import an RVTools export, then a later one', async ({ admin }) => {
  await createVlan(admin, { name: 'Importing', cidr: '10.40.0.0/27' });
  const details = admin.url();
  await assign(admin, '10.40.0.20', 'entered-by-hand');

  await upload(admin, fixture('rvtools.xlsx'));
  await expect(admin.getByText('Import completed with 1 error(s). Added: 2, Updated: 0, Skipped: 1.')).toBeVisible();
  await expect(admin.getByText(/10\.40\.0\.20 is manually assigned/).first()).toBeVisible();
  await expect(admin.getByText(/192\.168\.99\.5 .* does not belong to any configured VLAN/).first()).toBeVisible();

  await admin.goto(details);
  await expect(row(admin, '10.40.0.10')).toContainText('web.corp.local');
  await expect(row(admin, '10.40.0.11')).toContainText('db.corp.local');
  await expect(row(admin, '10.40.0.12')).toContainText('Available');
  await expect(row(admin, '10.40.0.20')).toContainText('entered-by-hand');

  await upload(admin, fixture('rvtools-later.xlsx'));
  await expect(admin.getByText('Added: 0, Updated: 2, Skipped: 1.')).toBeVisible();
  await admin.goto(details);
  await expect(row(admin, '10.40.0.10')).toContainText('web-renamed.corp.local');
});

test('refuse a file that is not Excel', async ({ admin }) => {
  await upload(admin, { name: 'list.csv', mimeType: 'text/csv', buffer: Buffer.from('VM,IP') });
  await expect(admin.getByText('Only Excel files (.xlsx, .xls) are supported.')).toBeVisible();
});
