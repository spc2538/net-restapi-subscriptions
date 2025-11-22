# Main page

ASP.NET Core Identity App

[Swagger UI](http://localhost:8080/swagger/index.html)

## Install

```bash
docker exec -it net_restapi_subscriptions_debian_container /bin/bash
cd /opt/core
dotnet new webapi -n NetRestApiSubscriptions --output .
echo 'export PATH="$PATH:/root/.dotnet/tools"' >> ~/.bashrc
source ~/.bashrc

dotnet add package Microsoft.AspNetCore.Identity.EntityFrameworkCore
dotnet add package Pomelo.EntityFrameworkCore.MySql      # MySQL provider
dotnet add package Microsoft.EntityFrameworkCore.Design  # for migrations
dotnet add package Microsoft.EntityFrameworkCore.Tools
dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer
dotnet add package Microsoft.EntityFrameworkCore.Design  # for migrations
dotnet add package Swashbuckle.AspNetCore                # swagger
dotnet add package StackExchange.Redis                   # redis
# Serilog for log files
dotnet add package Serilog.AspNetCore
dotnet add package Serilog.Sinks.File
# Stripe
dotnet add package Stripe.net

dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate

# outside container
PATHG=dev
sudo chown -R $USER:$USER $PATHG
sudo chmod -R 775 $PATHG
sudo find $PATHG -type d -exec chmod 0775 "{}" \;
sudo find $PATHG -type f -exec chmod 0664 "{}" \;
```

## Reinstall

```bash
dotnet restore
echo 'export PATH="$PATH:/root/.dotnet/tools"' >> ~/.bashrc
source ~/.bashrc
dotnet tool install --global dotnet-ef
# on error
dotnet tool install --global dotnet-ef --version 9.0.11
dotnet ef database update

```

## Create and apply new migration

```bash
echo 'export PATH="$PATH:/root/.dotnet/tools"' >> ~/.bashrc
source ~/.bashrc
dotnet ef migrations add AddSubscriptionModels
dotnet ef database update
```

## Database connection from container

```bash
redis-cli -u redis://default:12345@redis:6379/0
mysql -h mariadb -u administrator -p
```

## Install stripe CLI

[Stripe CLI](https://docs.stripe.com/stripe-cli/install?install-method=apt)
[Releases](https://github.com/stripe/stripe-cli/releases)

```bash
wget https://github.com/stripe/stripe-cli/releases/download/v1.32.0/stripe_1.32.0_linux_amd64.deb
dpkg -i stripe_1.32.0_linux_amd64.deb
rm stripe_1.32.0_linux_amd64.deb
stripe login
```

## Stripe Webhooks local testing 

```bash
stripe listen --forward-to localhost:8080/api/stripewebhook
```

# Current endpoints working Nov 8 2025

![Alt text](screenshots/nov_8_2025_8_55pm_endpoints.png)

# Update - Administrator role endpoints, added password recovery endpoints logic with Gmail STMP, works without frontend

![Alt text](screenshots/nov_9_2025_10_02pm_endpoints.png)

# Update - Subscriptions based business logic integration

![Alt text](screenshots/nov_11_2025_11_33pm_endpoints.png)

![Alt text](screenshots/nov_11_2025_11_34pm_endpoints.png)

# Coming soon - Stripe integration for subscriptions purchasing and canceling

# Coming soon - Firebase Authentication login integration with Google

# Coming soon - AWS S3 documents storage integration with .NET