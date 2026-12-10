FROM node:24-alpine AS dependencies
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci

FROM node:24-alpine AS build
WORKDIR /app
ARG API_BASE_URL=http://api:8080
ARG NEXT_PUBLIC_ECHO_OWNER_MATCH_COUNT=5
ARG NEXT_PUBLIC_ECHO_OTHER_MATCH_COUNT=3
ARG NEXT_PUBLIC_ECHO_OTHER_PLAYER_COUNT=9
ENV API_BASE_URL=$API_BASE_URL \
    NEXT_TELEMETRY_DISABLED=1 \
    NEXT_PUBLIC_ECHO_OWNER_MATCH_COUNT=$NEXT_PUBLIC_ECHO_OWNER_MATCH_COUNT \
    NEXT_PUBLIC_ECHO_OTHER_MATCH_COUNT=$NEXT_PUBLIC_ECHO_OTHER_MATCH_COUNT \
    NEXT_PUBLIC_ECHO_OTHER_PLAYER_COUNT=$NEXT_PUBLIC_ECHO_OTHER_PLAYER_COUNT
COPY --from=dependencies /app/node_modules ./node_modules
COPY package.json package-lock.json next.config.ts tsconfig.json next-env.d.ts postcss.config.mjs ./
COPY app ./app
COPY src ./src
COPY public ./public
RUN npm run build

FROM node:24-alpine AS runtime
WORKDIR /app
ENV HOSTNAME=0.0.0.0 \
    NODE_ENV=production \
    NEXT_TELEMETRY_DISABLED=1 \
    PORT=3000
RUN addgroup --system --gid 1001 nodejs \
    && adduser --system --uid 1001 nextjs
COPY --from=build --chown=nextjs:nodejs /app/public ./public
COPY --from=build --chown=nextjs:nodejs /app/.next/standalone ./
COPY --from=build --chown=nextjs:nodejs /app/.next/static ./.next/static
USER nextjs
EXPOSE 3000
CMD ["node", "server.js"]
