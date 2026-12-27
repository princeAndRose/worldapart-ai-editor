import { defineConfig } from 'vite'

export default defineConfig(({ mode }) => ({ publicDir: mode === 'workshop' ? 'vendor/workshop-public' : 'light' }))
