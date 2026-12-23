using KSP.Localization;
using System;
using System.Text;
using UnityEngine;

namespace SpaceTuxUtility
{
    public static class Format_Time
    {
        /// <summary>
        /// Formats a time in seconds, using the length of the day and year of the home planet.
        /// </summary>
        /// <param name="value">Time in seconds, may be negative</param>
        /// <param name="numDecimals">Decimals for the seconds, only used when the time is less than a minute</param>
        /// <param name="hideZeroValues">If true, units that are zero are left out (best used with expanded)</param>
        /// <param name="expanded">If true, units are shown with letters (1d 2h 3m 4s) instead of colons</param>
        public static string FormatTime(double value, int numDecimals = 0, bool hideZeroValues = false, bool expanded = false)
        {
            const double SECONDS_PER_MINUTE = 60.0;
            const double MINUTES_PER_HOUR = 60.0;

            // Planetarium is not available before a game is loaded; fall back to Kerbin's day and year
            double HOURS_PER_DAY = 6.0;
            double DAYS_PER_YEAR = 426.0;
            if (Planetarium.fetch != null && Planetarium.fetch.Home != null)
            {
                HOURS_PER_DAY = Planetarium.fetch.Home.solarDayLength / MINUTES_PER_HOUR / SECONDS_PER_MINUTE;
                DAYS_PER_YEAR = Planetarium.fetch.Home.orbit.period / HOURS_PER_DAY / MINUTES_PER_HOUR / SECONDS_PER_MINUTE;
            }

            string sign = "";
            if (value < 0.0)
            {
                sign = "-";
                value = -value;
            }

            // Split from the largest unit down, on the remaining seconds: the day and year of the
            // home planet are not a whole number of hours/days, so truncating per unit gives wrong results
            const double SECONDS_PER_HOUR = MINUTES_PER_HOUR * SECONDS_PER_MINUTE;
            double secondsPerDay = HOURS_PER_DAY * SECONDS_PER_HOUR;
            double secondsPerYear = DAYS_PER_YEAR * secondsPerDay;

            // A tiny offset so a value like (day + 5) does not come out as 1 day and 4.9999999 seconds
            double seconds = value + 1e-6;

            long years = (long)(seconds / secondsPerYear);
            seconds -= years * secondsPerYear;

            long days = (long)(seconds / secondsPerDay);
            seconds -= days * secondsPerDay;

            long hours = (long)(seconds / SECONDS_PER_HOUR);
            seconds -= hours * SECONDS_PER_HOUR;

            long minutes = (long)(seconds / SECONDS_PER_MINUTE);
            seconds -= minutes * SECONDS_PER_MINUTE;
            if (seconds < 0)
                seconds = 0;

            // The sign is added at the end, so it does not count as a shown unit
            StringBuilder str = new StringBuilder();

            // A unit is shown once a larger unit was shown (unless it is zero and zero values are hidden),
            // or when it is not zero. Minutes are always shown when nothing else is, unless zero values are hidden.
            if (years > 0)
                str.Append(years.ToString("#0") + Localizer.Format("#LOC_SpaceTuxLib_13"));

            if (days > 0 || (str.Length > 0 && !hideZeroValues))
                str.Append(days.ToString("##0") + Localizer.Format("#LOC_SpaceTuxLib_14"));

            if (hours > 0 || (str.Length > 0 && !hideZeroValues))
                str.Append(hours.ToString("00") + (expanded ? Localizer.Format("#LOC_SpaceTuxLib_15") : ":"));

            if (minutes > 0 || !hideZeroValues)
                str.Append(minutes.ToString("00") + (expanded ? Localizer.Format("#LOC_SpaceTuxLib_16") : ":"));

            bool largerUnitShown = years > 0 || days > 0 || hours > 0 || minutes > 0;
            if (!hideZeroValues || Math.Floor(seconds) > 0 || str.Length == 0 || (!largerUnitShown && numDecimals > 0))
            {
                string secondsString;
                if (!largerUnitShown && numDecimals > 0)
                {
                    // ToString always rounds and we want to truncate, so format with an
                    // extra decimal place and then lop it off
                    string format = "00." + new String('0', numDecimals + 1);
                    secondsString = seconds.ToString(format);
                    secondsString = secondsString.Substring(0, secondsString.Length - 1);
                }
                else
                {
                    secondsString = Math.Floor(seconds).ToString("00");
                }
                str.Append(secondsString);
                str.Append(expanded ? Localizer.Format("#LOC_SpaceTuxLib_17") : "");
            }

            return sign + str.ToString().TrimEnd(':');
        }
    }
}
