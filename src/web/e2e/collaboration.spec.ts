import { test, expect } from '@playwright/test';

test('administrator can collaborate on an issue through the Angular UI', async ({ page }) => {
  const password = process.env.CI_BOOTSTRAP_PASSWORD;
  if (!password) throw new Error('CI_BOOTSTRAP_PASSWORD is required');
  await page.goto('http://localhost:4200');
  await page.getByLabel('Email address').fill('ci-admin@example.invalid');
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Projects', exact: true })).toBeVisible();
  await page.getByLabel('Project key').fill('BROWSER');
  await page.getByLabel('Project name').fill('Browser regression');
  await page.getByRole('button', { name: 'Create project' }).click();
  await page.locator('#issueProject').selectOption({ label: 'BROWSER — Browser regression' });
  await page.getByLabel('Title', { exact: true }).fill('Collaboration regression');
  await page.getByRole('button', { name: 'Create issue' }).click();
  await page.getByRole('button', { name: 'Discussion', exact: true }).click();
  const discussion = page.getByRole('region', { name: 'Issue discussion' });
  await discussion.getByLabel('Comment', { exact: true }).fill('Browser comment <b>literal</b>');
  await discussion.getByRole('button', { name: 'Post comment' }).click();
  await expect(discussion.getByText('Browser comment <b>literal</b>', { exact: true })).toBeVisible();
  await discussion.getByRole('button', { name: 'Close discussion' }).click();
  await page.getByRole('button', { name: 'Attachments', exact: true }).click();
  const attachments = page.getByRole('region', { name: 'Issue attachments' });
  await attachments.getByLabel('Choose file').setInputFiles({ name: 'regression.txt', mimeType: 'text/plain', buffer: Buffer.from('browser regression') });
  await attachments.getByRole('button', { name: 'Upload', exact: true }).click();
  await expect(attachments.getByText('regression.txt (18 bytes)')).toBeVisible();
  const download = page.waitForEvent('download');
  await attachments.getByRole('link', { name: 'Download' }).click();
  expect((await download).suggestedFilename()).toBe('regression.txt');
  page.once('dialog', dialog => dialog.accept());
  await attachments.getByRole('button', { name: 'Delete', exact: true }).click();
  await expect(attachments.getByText('No attachments on this list.')).toBeVisible();
  await attachments.getByRole('button', { name: 'Close attachments' }).click();
  await page.getByRole('button', { name: 'History', exact: true }).click();
  const history = page.getByRole('region', { name: 'Issue activity' });
  await expect(history.locator('article').first()).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});

test('project member can delete only their own attachment through the UI', async ({ browser }) => {
  const password = process.env.CI_BOOTSTRAP_PASSWORD;
  if (!password) throw new Error('CI_BOOTSTRAP_PASSWORD is required');
  // Bound individual actions so a missing control reports its locator before the test deadline.
  test.setTimeout(60000);
  const admin = await browser.newContext();
  const member = await browser.newContext();
  try {
    const api = admin.request;
    const base = 'http://localhost:5080/api';
    const csrf = async () => {
      const response = await api.get(base + '/auth/csrf');
      expect(response.ok()).toBeTruthy();
      return { 'X-XSRF-TOKEN': (await response.json()).token };
    };
    expect((await api.post(base + '/auth/login', { headers: await csrf(), data: { email: 'ci-admin@example.invalid', password } })).status()).toBe(200);
    const headers = await csrf();
    const user = await api.post(base + '/users', { headers, data: { email: 'browser-member@example.invalid', password } });
    expect(user.status()).toBe(201);
    const userId = (await user.json()).id;
    const project = await api.post(base + '/projects', { headers, data: { key: 'PERM', name: 'Permission regression' } });
    expect(project.status()).toBe(201);
    const projectId = (await project.json()).id;
    const projectUrl = base + '/projects/' + projectId;
    expect((await api.put(projectUrl + '/members/' + userId, { headers })).status()).toBe(204);
    const issue = await api.post(projectUrl + '/issues', { headers, data: { title: 'Attachment ownership', type: 'Task', priority: 'Medium' } });
    expect(issue.status()).toBe(201);
    const attachmentUrl = projectUrl + '/issues/' + (await issue.json()).id + '/attachments';
    expect((await api.post(attachmentUrl + '?name=admin-owned.txt', { headers: { ...headers, 'Content-Type': 'application/octet-stream' }, data: Buffer.from('admin') })).status()).toBe(201);
    const page = await member.newPage();
    page.setDefaultTimeout(10000);
    await page.goto('http://localhost:4200');
    await page.getByLabel('Email address').fill('browser-member@example.invalid');
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await expect(page.getByRole('heading', { name: 'Assigned projects' })).toBeVisible();
    await page.locator('#issueProject').selectOption({ label: 'PERM — Permission regression' });
    await expect(page.getByText('Attachment ownership', { exact: true }).first()).toBeVisible();
    await page.getByRole('button', { name: 'Attachments', exact: true }).click();
    const attachments = page.getByRole('region', { name: 'Issue attachments' });
    await expect(attachments.getByText('admin-owned.txt (5 bytes)')).toBeVisible();
    await expect(attachments.getByRole('button', { name: 'Delete', exact: true })).toHaveCount(0);
    await attachments.getByLabel('Choose file').setInputFiles({ name: 'member-owned.txt', mimeType: 'text/plain', buffer: Buffer.from('member') });
    await attachments.getByRole('button', { name: 'Upload', exact: true }).click();
    await expect(attachments.getByText('member-owned.txt (6 bytes)')).toBeVisible();
    await expect(attachments.getByRole('button', { name: 'Delete', exact: true })).toHaveCount(1);
    page.once('dialog', dialog => dialog.accept());
    await attachments.getByRole('button', { name: 'Delete', exact: true }).click();
    await expect(attachments.getByText('member-owned.txt (6 bytes)')).toHaveCount(0);
    await expect(attachments.getByText('admin-owned.txt (5 bytes)')).toBeVisible();
    await expect(attachments.getByRole('button', { name: 'Delete', exact: true })).toHaveCount(0);
    await expect(page.getByRole('alert')).toHaveCount(0);
  } finally {
    await member.close();
    await admin.close();
  }
});
