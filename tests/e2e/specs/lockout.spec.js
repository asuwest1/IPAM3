const { test, expect, signIn } = require('../helpers');

test('five wrong passwords block even the right one', async ({ page }) => {
  await page.goto('/Account/Login');
  await signIn(page); // clears earlier failures
  await page.getByRole('button', { name: 'Sign out' }).click();

  for (let i = 0; i < 5; i++) {
    await signIn(page, 'not the password');
    await expect(page.getByText('The user name or password is incorrect.')).toBeVisible();
  }
  await signIn(page);
  await expect(page.getByText('Too many failed attempts.')).toBeVisible();
});
