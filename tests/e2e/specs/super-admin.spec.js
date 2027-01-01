const { test, expect, signIn } = require('../helpers');

test('visitors who are not signed in are refused everywhere', async ({ page }) => {
  for (const url of ['/', '/Vlans', '/Vlans/Create', '/IpAddresses', '/Import', '/Access']) {
    const response = await page.goto(url);
    expect(response.status(), url).toBe(401);
    await expect(page.getByRole('heading', { name: 'Access denied' })).toBeVisible();
  }
});

test('the super admin signs in, sees every screen and signs out', async ({ page }) => {
  await page.goto('/Vlans');
  await page.getByRole('link', { name: 'Super admin sign-in' }).click();
  await signIn(page);
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

  const nav = page.getByRole('navigation');
  for (const [link, heading] of [
    ['VLANs', 'VLANs'], ['IP Addresses', 'Assigned IP Addresses'], ['Import', 'RVTools Import'], ['Access', 'Access'],
  ]) {
    await nav.getByRole('link', { name: link, exact: true }).click();
    await expect(page.getByRole('heading', { name: heading, exact: true })).toBeVisible();
  }

  await page.getByRole('button', { name: 'Sign out' }).click();
  await expect(page).toHaveURL(/\/Account\/Login/);
  expect((await page.goto('/Vlans')).status()).toBe(401);
});

test('a wrong password is refused', async ({ page }) => {
  await page.goto('/Account/Login');
  await signIn(page, 'not the password');
  await expect(page.getByText('The user name or password is incorrect.')).toBeVisible();
  expect((await page.goto('/')).status()).toBe(401);
});
